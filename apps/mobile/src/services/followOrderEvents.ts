import type { Order } from '../types/orders';
import type { OrderStreamHandlers } from './readOrderEvents';

export type ConnectionState = 'connecting' | 'connected' | 'reconnecting';

type OpenStream = (signal: AbortSignal, handlers: OrderStreamHandlers) => Promise<void>;

const defaultRetryMs = 3000;
const maximumRetryMs = 30000;

export async function followOrderEvents(
  openStream: OpenStream,
  signal: AbortSignal,
  onOrder: (order: Order) => void,
  onConnectionState: (state: ConnectionState) => void,
): Promise<void> {
  let retryMs = defaultRetryMs;
  let delayMs = retryMs;

  while (!signal.aborted) {
    try {
      await openStream(signal, {
        onOpen: () => {
          if (!signal.aborted) {
            onConnectionState('connected');
          }
        },
        onRetry: (milliseconds) => {
          retryMs = Math.min(maximumRetryMs, Math.max(1000, milliseconds));
        },
        onOrder: (order) => {
          if (!signal.aborted) {
            delayMs = retryMs;
            onOrder(order);
          }
        },
      });
    } catch {
      // A disconnected or failed stream is reopened after a bounded delay.
    }

    if (signal.aborted) {
      return;
    }

    onConnectionState('reconnecting');
    await waitForRetry(Math.max(delayMs, retryMs), signal);
    delayMs = Math.min(maximumRetryMs, Math.max(delayMs, retryMs) * 2);
  }
}

function waitForRetry(milliseconds: number, signal: AbortSignal): Promise<void> {
  return new Promise((resolve) => {
    const finish = () => {
      clearTimeout(timer);
      signal.removeEventListener('abort', finish);
      resolve();
    };
    const timer = setTimeout(finish, milliseconds);
    signal.addEventListener('abort', finish, { once: true });

    if (signal.aborted) {
      finish();
    }
  });
}
