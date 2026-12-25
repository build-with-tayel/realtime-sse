#!/usr/bin/env bash
set -euo pipefail

base_url="${1:?Specify the API URL}"
base_url="${base_url%/}"
environment="${2:?Specify dev, staging, or prod}"
case "$environment" in dev|staging|prod) ;; *) exit 2 ;; esac

scratch_dir=$(mktemp -d)
stream_pid=''
cleanup() {
  if [[ -n "$stream_pid" ]]; then
    kill "$stream_pid" 2>/dev/null || true
    wait "$stream_pid" 2>/dev/null || true
  fi
  rm -f "$scratch_dir/headers" "$scratch_dir/events"
  rmdir "$scratch_dir"
}
trap cleanup EXIT

curl --fail --silent --show-error --max-time 10 --retry 12 --retry-all-errors --retry-delay 5 "$base_url/health" |
  jq -e '.status == "Healthy"' >/dev/null

if [[ "$environment" == prod ]]; then
  for endpoint in /openapi/v1.json /swagger/index.html; do
    [[ $(curl --silent --show-error --max-time 10 --output /dev/null --write-out '%{http_code}' "$base_url$endpoint") == 404 ]]
  done
else
  curl --fail --silent --show-error --max-time 10 "$base_url/openapi/v1.json" |
    jq -e '.paths["/orders/{id}/stream"].get.responses["200"].content["text/event-stream"]' >/dev/null
  curl --fail --silent --show-error --max-time 10 "$base_url/swagger/index.html" >/dev/null
fi

order=$(curl --fail --silent --show-error --max-time 10 -X POST "$base_url/orders")
jq -e '.status == "Placed" and .version == 0' <<< "$order" >/dev/null
order_id=$(jq -er '.id' <<< "$order")

curl --fail --silent --show-error --no-buffer --max-time 45 \
  --header 'Accept: text/event-stream' --dump-header "$scratch_dir/headers" \
  "$base_url/orders/$order_id/stream" > "$scratch_dir/events" &
stream_pid=$!

# Wait for a complete initial snapshot before advancing the order.
for ((attempt = 0; attempt < 100; attempt++)); do
  if sed -n 's/^data: //p' "$scratch_dir/events" |
    jq -se --arg id "$order_id" 'length == 1 and .[0].id == $id and .[0].status == "Placed" and .[0].version == 0' >/dev/null 2>&1; then
    break
  fi
  kill -0 "$stream_pid"
  sleep 0.1
done
grep -qi '^content-type: text/event-stream' "$scratch_dir/headers"
grep -q '^id: 0$' "$scratch_dir/events"
sed -n 's/^data: //p' "$scratch_dir/events" |
  jq -se --arg id "$order_id" 'length == 1 and .[0].id == $id and .[0].status == "Placed" and .[0].version == 0' >/dev/null

# An idle connection must emit a comment without publishing a new order event.
for ((attempt = 0; attempt < 250; attempt++)); do
  if grep -q '^: heartbeat$' "$scratch_dir/events"; then
    break
  fi
  kill -0 "$stream_pid"
  sleep 0.1
done
grep -q '^: heartbeat$' "$scratch_dir/events"

for expected in Preparing OnTheWay Delivered; do
  curl --fail --silent --show-error --max-time 10 -X POST "$base_url/orders/$order_id/advance" |
    jq -e --arg status "$expected" '.status == $status' >/dev/null
done

# Delivered must close the stream successfully before curl's overall deadline.
wait "$stream_pid"
stream_pid=''
sed -n 's/^id: //p' "$scratch_dir/events" | jq -se '. == [0,1,2,3]' >/dev/null
[[ $(grep -c '^event: order-status$' "$scratch_dir/events") == 4 ]]
[[ $(grep -c '^retry: 3000$' "$scratch_dir/events") == 4 ]]
sed -n 's/^data: //p' "$scratch_dir/events" |
  jq -se --arg id "$order_id" '
    all(.[]; .id == $id) and
    map(.version) == [0,1,2,3] and
    map(.status) == ["Placed","Preparing","OnTheWay","Delivered"]
  ' >/dev/null

echo "SSE smoke checks passed ($environment): initial snapshot, heartbeat, ordered updates and terminal close."
