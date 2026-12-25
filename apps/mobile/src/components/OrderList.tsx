import { StyleSheet, Text, View } from 'react-native';
import { useOrderStream } from '../hooks/useOrderStream';
import type { Order } from '../types/orders';
import { OrderProgress } from './OrderProgress';

type OrderListProps = {
  orders: Order[];
  onOrderUpdated: (order: Order) => void;
};

const statusLabels = {
  Placed: 'Placed',
  Preparing: 'Preparing',
  OnTheWay: 'On the way',
  Delivered: 'Delivered',
} as const;

export function OrderList({ orders, onOrderUpdated }: OrderListProps) {
  if (orders.length === 0) {
    return <Text style={styles.empty}>Create an order to start the demo.</Text>;
  }

  return (
    <View style={styles.list}>
      {orders.map((order) => (
        <OrderCard key={order.id} order={order} onOrderUpdated={onOrderUpdated} />
      ))}
    </View>
  );
}

function OrderCard({
  order,
  onOrderUpdated,
}: {
  order: Order;
  onOrderUpdated: (order: Order) => void;
}) {
  const connection = useOrderStream(order.id, order.status === 'Delivered', onOrderUpdated);
  const labels = {
    connecting: 'Connecting',
    connected: 'Connected',
    reconnecting: 'Reconnecting',
    completed: 'Completed',
  } as const;

  return (
    <View style={styles.card}>
      <View style={styles.header}>
        <Text style={styles.id}>{order.id}</Text>
        <Text style={styles.status}>{statusLabels[order.status]}</Text>
      </View>
      <View style={styles.details}>
        <Text style={styles.version}>Version {order.version}</Text>
        <Text
          accessibilityLabel={`Stream: ${labels[connection]}`}
          style={[
            styles.connection,
            connection === 'connected' && styles.connected,
            connection === 'reconnecting' && styles.reconnecting,
          ]}
        >
          {labels[connection]}
        </Text>
      </View>
      <OrderProgress status={order.status} />
    </View>
  );
}

const styles = StyleSheet.create({
  empty: {
    color: '#64748b',
    fontSize: 15,
    marginTop: 28,
    textAlign: 'center',
  },
  list: {
    gap: 16,
    marginTop: 24,
  },
  card: {
    backgroundColor: '#ffffff',
    borderColor: '#e2e8f0',
    borderRadius: 18,
    borderWidth: 1,
    padding: 20,
  },
  header: {
    alignItems: 'center',
    flexDirection: 'row',
    justifyContent: 'space-between',
  },
  id: {
    color: '#0f172a',
    fontSize: 20,
    fontWeight: '800',
  },
  status: {
    color: '#1d4ed8',
    fontSize: 16,
    fontWeight: '700',
  },
  version: {
    color: '#64748b',
    fontSize: 13,
  },
  details: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    justifyContent: 'space-between',
    marginTop: 8,
  },
  connection: {
    backgroundColor: '#f1f5f9',
    color: '#475569',
    fontSize: 12,
    fontWeight: '600',
    borderRadius: 12,
    paddingHorizontal: 10,
    paddingVertical: 4,
  },
  connected: {
    backgroundColor: '#dcfce7',
    color: '#166534',
  },
  reconnecting: {
    backgroundColor: '#fef3c7',
    color: '#92400e',
  },
});
