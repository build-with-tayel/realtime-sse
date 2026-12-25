import { fetch } from 'expo/fetch';
import { config } from '../config';
import { readOrderEvents, type OrderStreamHandlers } from './readOrderEvents';

export async function subscribeToOrder(
  orderId: string,
  signal: AbortSignal,
  handlers: OrderStreamHandlers,
): Promise<void> {
  const response = await fetch(
    `${config.apiBaseUrl}/orders/${encodeURIComponent(orderId)}/stream`,
    {
      headers: { Accept: 'text/event-stream' },
      signal,
    },
  );

  if (
    !response.ok ||
    !response.body ||
    !response.headers.get('content-type')?.startsWith('text/event-stream')
  ) {
    await response.body?.cancel();
    throw new Error(`Could not open the event stream for ${orderId} (${response.status}).`);
  }

  await readOrderEvents(response.body, orderId, handlers);
}
