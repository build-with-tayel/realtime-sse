import { useEffect, useState } from 'react';
import { followOrderEvents, type ConnectionState } from '../services/followOrderEvents';
import { subscribeToOrder } from '../services/orderEvents';
import type { Order } from '../types/orders';

export function useOrderStream(
  orderId: string,
  delivered: boolean,
  onOrderUpdated: (order: Order) => void,
): ConnectionState | 'completed' {
  const [connection, setConnection] = useState<ConnectionState>('connecting');

  useEffect(() => {
    if (delivered) {
      return;
    }

    const controller = new AbortController();
    void followOrderEvents(
      (signal, handlers) => subscribeToOrder(orderId, signal, handlers),
      controller.signal,
      (order) => {
        onOrderUpdated(order);
        if (order.status === 'Delivered') {
          controller.abort();
        }
      },
      setConnection,
    );

    return () => controller.abort();
  }, [orderId, delivered, onOrderUpdated]);

  return delivered ? 'completed' : connection;
}
