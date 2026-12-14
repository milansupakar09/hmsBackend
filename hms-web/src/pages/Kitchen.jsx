import { useEffect, useState } from 'react'
import { api } from '../api/client'
import { KitchenTone, OrderType } from '../api/enums'
import { Badge, Button, Card, Empty, ErrorBox, PageHeader, Select, Spinner, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { useAction, useLoad } from '../lib/hooks'

const NEXT = { Pending: { status: 1, label: 'Start' }, Preparing: { status: 2, label: 'Ready' }, Ready: { status: 3, label: 'Served' } }
const TYPE = OrderType   // the API sends type and status as strings here

// Kitchen display: refreshes every 10 s; oldest tickets first
export default function Kitchen() {
  const toast = useToast()
  const [run] = useAction(toast)
  const venues = useLoad(() => api.get('/restaurants/venues'))
  const [venueId, setVenueId] = useState(null)
  useEffect(() => { if (!venueId && venues.data?.length) setVenueId(venues.data[0].id) }, [venues.data, venueId])

  const tickets = useLoad(() => (venueId ? api.get(`/restaurants/${venueId}/kitchen`) : Promise.resolve([])), [venueId], { refreshMs: 10000 })

  async function advance(t, item) {
    const next = NEXT[item.status]
    if (next && (await run(() => api.put(`/restaurant-orders/${t.orderId}/items/${item.id}/status`, { status: next.status })))) tickets.reload(true)
  }

  if (venues.loading) return <Spinner />
  if (venues.error) return <ErrorBox error={venues.error} onRetry={venues.reload} />
  if (!venues.data?.length) return <Empty>No restaurants yet.</Empty>

  return (
    <div className="stack">
      <PageHeader title="Kitchen" subtitle="Updates every 10 seconds"
        actions={<>
          {venues.data.length > 1 && <Select value={venueId} onChange={setVenueId} numeric options={venues.data.map((v) => ({ value: v.id, label: v.roomNumber }))} />}
          <Button variant="secondary" onClick={() => tickets.reload()}><Icon name="refresh" size={16} />Refresh</Button>
        </>} />
      <ErrorBox error={tickets.error} onRetry={tickets.reload} />
      {tickets.loading && !tickets.data ? <Spinner /> : !tickets.data?.length ? <Empty>No tickets. The kitchen is clear. 🎉</Empty> : (
        <div className="kitchen-grid">
          {tickets.data.map((t) => (
            <Card key={t.orderId}
              title={<span>#{t.orderId} · {t.tableNumber ? `Table ${t.tableNumber}` : t.roomNumber ? `Room ${t.roomNumber}` : t.guestName || TYPE[t.type]}</span>}
              actions={<Badge tone={t.waitingMinutes >= 20 ? 'red' : t.waitingMinutes >= 10 ? 'amber' : 'gray'}>{t.waitingMinutes} min</Badge>}>
              <div className="muted small" style={{ marginBottom: 4 }}>{TYPE[t.type]}</div>
              {t.items.map((it) => (
                <div key={it.id} className="ticket-item">
                  <div>
                    <strong>{it.quantity} ×</strong> <span className={`veg-dot ${it.isVeg ? 'veg' : 'nonveg'}`} />{it.name}
                    {it.notes && <div className="small" style={{ color: 'var(--warning)' }}>⚑ {it.notes}</div>}
                  </div>
                  <div className="row">
                    <Badge tone={KitchenTone[it.status]}>{it.status}</Badge>
                    {NEXT[it.status] && <Button size="sm" variant={it.status === 'Preparing' ? 'success' : 'secondary'} onClick={() => advance(t, it)}>{NEXT[it.status].label}</Button>}
                  </div>
                </div>
              ))}
            </Card>
          ))}
        </div>
      )}
    </div>
  )
}
