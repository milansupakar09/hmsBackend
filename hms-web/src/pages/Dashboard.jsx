import { useNavigate } from 'react-router-dom'
import { api, qs } from '../api/client'
import { BookingStatus, BookingStatusTone } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Card, ErrorBox, PageHeader, Spinner, Stat, Table } from '../components/ui'
import { date, isoDate, money } from '../lib/format'
import { useLoad } from '../lib/hooks'

export default function Dashboard() {
  const { user, can } = useAuth()
  const navigate = useNavigate()
  const today = isoDate()

  // Only ask for what the user is allowed to see
  const { data, loading, error, reload } = useLoad(async () => {
    const [bookings, rooms, orders, payments] = await Promise.all([
      can('Bookings.View') ? api.get('/bookings' + qs({ from: today, to: today })) : null,
      can('Rooms.View') ? api.get('/bedrooms') : null,
      can('Restaurant.Orders') ? api.get('/restaurant-orders' + qs({ status: 0 })) : null,
      can('Payments.View') ? api.get('/payments' + qs({ from: today, to: today })) : null,
    ])
    return { bookings, rooms, orders, payments }
  }, [], { refreshMs: 60000 })

  if (loading && !data) return <Spinner label="Loading dashboard" />

  const b = data?.bookings ?? []
  const arrivals = b.filter((x) => x.checkIn === today && x.status === 0)
  const inHouse = b.filter((x) => x.status === 1)
  const departures = inHouse.filter((x) => x.checkOut <= today)
  const rooms = (data?.rooms ?? []).filter((r) => r.isActive)

  const bookingCols = [
    { key: 'id', label: '#' },
    { key: 'customerName', label: 'Guest' },
    { key: 'roomNumber', label: 'Room' },
    { key: 'dates', label: 'Stay', render: (r) => `${date(r.checkIn)} → ${date(r.checkOut)}` },
    { key: 'status', label: 'Status', render: (r) => <Badge tone={BookingStatusTone[r.status]}>{BookingStatus[r.status]}</Badge> },
  ]

  return (
    <div className="stack">
      <PageHeader title={`Good ${new Date().getHours() < 12 ? 'morning' : new Date().getHours() < 17 ? 'afternoon' : 'evening'}, ${user}`} subtitle={date(today)} />
      <ErrorBox error={error} onRetry={reload} />

      <div className="stats">
        {data?.bookings && <Stat label="Arrivals today" value={arrivals.length} tone="blue" />}
        {data?.bookings && <Stat label="In house" value={inHouse.length} tone="green" />}
        {data?.bookings && <Stat label="Due to check out" value={departures.length} tone="amber" />}
        {data?.rooms && <Stat label="Bedrooms ready" value={`${rooms.filter((r) => r.isReady).length} / ${rooms.length}`} hint={`${rooms.filter((r) => !r.isReady).length} need cleaning`} />}
        {data?.orders && <Stat label="Open restaurant orders" value={data.orders.length} />}
        {data?.payments && <Stat label="Collected today" value={money(data.payments.net)} hint={`${data.payments.payments.length} transactions`} tone="green" />}
      </div>

      {data?.bookings && (
        <div className="grid-2">
          <Card title="Arriving today" padded={false}>
            <Table columns={bookingCols} rows={arrivals} onRowClick={(r) => navigate(`/bookings/${r.id}`)} empty="No arrivals today." />
          </Card>
          <Card title="Checking out" padded={false}>
            <Table columns={bookingCols} rows={departures} onRowClick={(r) => navigate(`/bookings/${r.id}`)} empty="No departures due." />
          </Card>
        </div>
      )}

      {!data?.bookings && !data?.rooms && !data?.orders && (
        <Card><p className="muted">Use the menu on the left to get started.</p></Card>
      )}
    </div>
  )
}
