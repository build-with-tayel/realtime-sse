import { createParser } from 'eventsource-parser';
import type { Order } from '../types/orders';

export type OrderStreamHandlers = {
  onOrder: (order: Order) => void;
  onOpen?: () => void;
  onRetry?: (milliseconds: number) => void;
};

export async function readOrderEvents(
  body: ReadableStream<Uint8Array>,
  orderId: string,
  handlers: OrderStreamHandlers,
): Promise<void> {
  const reader = body.getReader();
  const decoder = new TextDecoder();
  const parser = createParser({
    onEvent(event) {
      if (event.event !== 'order-status') {
        return;
      }

      const order = JSON.parse(event.data) as Order;
      if (order.id !== orderId || String(order.version) !== event.id) {
        throw new Error('Received an invalid order event.');
      }

      handlers.onOrder(order);
    },
    onRetry: handlers.onRetry,
  });

  try {
    handlers.onOpen?.();
    while (true) {
      const { done, value } = await reader.read();
      if (done) {
        parser.feed(decoder.decode());
        break;
      }

      parser.feed(decoder.decode(value, { stream: true }));
    }
  } finally {
    // Cancel an unfinished stream if parsing or an event handler fails.
    await reader.cancel().catch(() => undefined);
    reader.releaseLock();
  }
}
