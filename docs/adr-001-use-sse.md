# ADR 001: Use Server-Sent Events

**Status:** Accepted

## Context

The order tracker needs timely server-to-client updates. The mobile app already uses ordinary HTTP to create orders, and each order progresses through a small set of states.

## Decision

Stream versioned order snapshots through an SSE endpoint over HTTP. Send heartbeat comments during idle periods, reconnect after interruptions, and close the subscription when delivery completes.

## Consequences

SSE reduces repeated polling requests and delivers updates promptly over one open response. The server must maintain live subscribers, handle cancellation, and account for proxy buffering and connection timeouts. Reconnection returns the latest snapshot, so a durable replay mechanism would be needed if every missed event mattered.
