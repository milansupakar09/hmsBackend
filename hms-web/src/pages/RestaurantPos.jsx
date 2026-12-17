import { useEffect, useMemo, useState } from 'react'
import { api, openHtml, qs } from '../api/client'
import { KitchenTone, OrderType, PaymentMethodOptions } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Empty, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Tabs, useConfirm, useForm, useToast } from '../components/ui'
import { money } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

const TYPE_NAMES = ['DineIn', 'RoomService', 'Takeaway']

export default function RestaurantPos() {
  const toast = useToast()
  const venues = useLoad(() => api.get('/restaurants/venues'))
  const [venueId, setVenueId] = useState(null)

  useEffect(() => {
    if (!venueId && venues.data?.length) setVenueId(venues.data.find((v) => v.isActive)?.id ?? venues.data[0].id)
  }, [venues.data, venueId])

  if (venues.loading) return <Spinner label="Loading restaurants" />
  if (venues.error) return <ErrorBox error={venues.error} onRetry={venues.reload} />
  if (!venues.data?.length) return <Empty>No restaurants yet. Add one under Rooms & venues → Restaurants.</Empty>

  return (
    <div className="stack">
      <PageHeader title="Restaurant orders" subtitle="Dine-in, room service and takeaway"
        actions={venues.data.length > 1 && (
          <Select value={venueId} onChange={setVenueId} numeric options={venues.data.map((v) => ({ value: v.id, label: v.roomNumber }))} />
        )} />
      {venueId && <Pos key={venueId} venue={venues.data.find((v) => v.id === venueId)} toast={toast} />}
    </div>
  )
}

function Pos({ venue, toast }) {
  const { can } = useAuth()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [selectedId, setSelectedId] = useState(null)
  const [newOrder, setNewOrder] = useState(null)     // { type, tableId?, bookingId?, guestName?, covers }
  const [cart, setCart] = useState([])               // [{ menuItemId, name, price, quantity, notes }]
  const [dialog, setDialog] = useState(null)         // 'settle' | 'discount' | 'cancel'
  const [category, setCategory] = useState('All')

  const tables = useLoad(() => api.get(`/restaurants/${venue.id}/tables`), [venue.id], { refreshMs: 20000 })
  const orders = useLoad(() => api.get('/restaurant-orders' + qs({ restaurantId: venue.id, status: 0 })), [venue.id], { refreshMs: 20000 })
  const menu = useLoad(() => api.get(`/restaurants/${venue.id}/menu`), [venue.id])
  const inHouse = useLoad(() => (can('Bookings.View') ? api.get('/bookings' + qs({ status: 1 })) : Promise.resolve([])), [])

  const selected = orders.data?.find((o) => o.id === selectedId) ?? null
  const categories = useMemo(() => ['All', ...new Set((menu.data ?? []).map((m) => m.category))], [menu.data])
  const items = (menu.data ?? []).filter((m) => category === 'All' || m.category === category)
  const refresh = () => { orders.reload(true); tables.reload(true) }

  function pickTable(t) {
    if (!t.isActive) return
    if (t.openOrderId) { setSelectedId(t.openOrderId); setNewOrder(null) }
    else { setSelectedId(null); setNewOrder({ type: 0, tableId: t.id, tableNumber: t.tableNumber, covers: Math.min(2, t.seats) }); setCart([]) }
  }

  function addToCart(m) {
    if (!selected && !newOrder) return toast.info('Pick a table, or start a room-service / takeaway order first.')
    setCart((c) => {
      const hit = c.find((x) => x.menuItemId === m.id)
      return hit ? c.map((x) => (x === hit ? { ...x, quantity: x.quantity + 1 } : x)) : [...c, { menuItemId: m.id, name: m.name, price: m.priceWithGst, quantity: 1, notes: '' }]
    })
  }

  async function sendToKitchen() {
    const lines = cart.map(({ menuItemId, quantity, notes }) => ({ menuItemId, quantity, notes: notes || null }))
    if (selected) {
      if (await run(() => api.post(`/restaurant-orders/${selected.id}/items`, { items: lines }), 'Sent to kitchen')) { setCart([]); refresh() }
    } else {
      const body = { restaurantId: venue.id, type: newOrder.type, tableId: newOrder.tableId ?? null, bookingId: newOrder.bookingId ?? null, guestName: newOrder.guestName || null, covers: newOrder.covers || null, items: lines }
      const o = await run(() => api.post('/restaurant-orders', body), (r) => `Order #${r.id} sent to kitchen`)
      if (o) { setCart([]); setNewOrder(null); setSelectedId(o.id); refresh() }
    }
  }

  async function removeItem(item) {
    if (!(await confirm(`Remove ${item.quantity} × ${item.name}?`, { confirmLabel: 'Remove', danger: true }))) return
    if (await run(() => api.del(`/restaurant-orders/${selected.id}/items/${item.id}`), 'Item removed')) refresh()
  }

  async function serve(item) {
    if (await run(() => api.put(`/restaurant-orders/${selected.id}/items/${item.id}/status`, { status: 3 }))) refresh()
  }

  async function toggleServiceCharge() {
    if (await run(() => api.put(`/restaurant-orders/${selected.id}/service-charge`, { accepted: !selected.serviceChargeAccepted }))) refresh()
  }

  const cartTotal = cart.reduce((s, x) => s + x.price * x.quantity, 0)
  const freeTables = (tables.data ?? []).filter((t) => t.isActive && !t.openOrderId).length

  return (
    <>
      <div className="grid-2" style={{ gridTemplateColumns: 'minmax(0, 1.4fr) minmax(320px, 1fr)', alignItems: 'start' }}>
        <div className="stack">
          <Card title={`Tables · ${freeTables} free`} actions={<>
            <Button size="sm" variant="secondary" onClick={() => { setSelectedId(null); setNewOrder({ type: 2, guestName: '', covers: 1 }); setCart([]) }}>Takeaway</Button>
            {venue.roomServiceAvailable && <Button size="sm" variant="secondary" onClick={() => { setSelectedId(null); setNewOrder({ type: 1, bookingId: null }); setCart([]) }}>Room service</Button>}
          </>}>
            <ErrorBox error={tables.error} onRetry={tables.reload} />
            {!tables.data?.length ? <Empty>No tables set up. Add them under Menu & tables.</Empty> : (
              <div className="tables-grid">
                {tables.data.map((t) => (
                  <button key={t.id} className={`table-tile ${t.openOrderId ? 'busy' : ''} ${!t.isActive ? 'inactive' : ''} ${(selected?.tableId === t.id || newOrder?.tableId === t.id) ? 'selected' : ''}`} onClick={() => pickTable(t)}>
                    <strong>{t.tableNumber}</strong>
                    <span className="muted small">{t.seats} seats · {!t.isActive ? 'off' : t.openOrderId ? `#${t.openOrderId}` : 'free'}</span>
                  </button>
                ))}
              </div>
            )}
          </Card>

          <Card title="Menu">
            <Tabs tabs={categories.map((c) => ({ value: c, label: c }))} value={category} onChange={setCategory} />
            {menu.loading ? <Spinner /> : !items.length ? <Empty>No menu items. Add them under Menu & tables.</Empty> : (
              <div className="menu-grid">
                {items.map((m) => (
                  <button key={m.id} className="menu-item" disabled={!m.isAvailable} onClick={() => addToCart(m)} title={m.description || ''}>
                    <span><span className={`veg-dot ${m.isVeg ? 'veg' : 'nonveg'}`} />{m.name}</span>
                    <span className="muted small">{money(m.priceWithGst)} {!m.isAvailable && '· sold out'}</span>
                  </button>
                ))}
              </div>
            )}
          </Card>

          <Card title="Open orders" padded={false}>
            {!orders.data?.length ? <Empty>No open orders.</Empty> : (
              <div className="card-body row">
                {orders.data.map((o) => (
                  <Button key={o.id} size="sm" variant={o.id === selectedId ? 'primary' : 'secondary'} onClick={() => { setSelectedId(o.id); setNewOrder(null); setCart([]) }}>
                    #{o.id} · {o.tableNumber ? `Table ${o.tableNumber}` : OrderType[o.type]} · {money(o.estimatedTotal)}
                  </Button>
                ))}
              </div>
            )}
          </Card>
        </div>

        {/* ---- ticket ---- */}
        <Card title={selected ? `Order #${selected.id}` : newOrder ? `New ${OrderType[TYPE_NAMES[newOrder.type]].toLowerCase()} order` : 'Order'}
          actions={selected && <Badge tone="blue">{selected.tableNumber ? `Table ${selected.tableNumber}` : OrderType[selected.type]}</Badge>}>
          {!selected && !newOrder && <Empty>Pick a table, or start a takeaway or room-service order.</Empty>}

          {newOrder && (
            <div className="form-grid" style={{ marginBottom: 12 }}>
              {newOrder.type === 0 && <Field label="Table"><Input value={newOrder.tableNumber} disabled /></Field>}
              {newOrder.type === 1 && (
                <Field label="Room (checked-in guest)" span={2}>
                  <Select value={newOrder.bookingId} onChange={(v) => setNewOrder((o) => ({ ...o, bookingId: v }))} placeholder="Choose room…" numeric
                    options={(inHouse.data ?? []).map((b) => ({ value: b.id, label: `${b.roomNumber} · ${b.customerName}` }))} />
                </Field>
              )}
              {newOrder.type === 2 && <Field label="Guest name"><Input value={newOrder.guestName} onChange={(v) => setNewOrder((o) => ({ ...o, guestName: v }))} /></Field>}
              {newOrder.type !== 1 && <Field label="Covers"><NumberInput value={newOrder.covers} min={1} onChange={(v) => setNewOrder((o) => ({ ...o, covers: v }))} /></Field>}
            </div>
          )}

          {selected && (
            <div style={{ marginBottom: 12 }}>
              {selected.items.map((it) => (
                <div key={it.id} className="order-line">
                  <span><span className={`veg-dot ${it.isVeg ? 'veg' : 'nonveg'}`} />{it.quantity} × {it.name}{it.notes && <span className="muted small"> · {it.notes}</span>}</span>
                  <span className="mono">{money(it.amount)}</span>
                  <span><Badge tone={KitchenTone[it.status]}>{it.status}</Badge></span>
                  <span className="row" style={{ justifyContent: 'flex-end' }}>
                    {it.status === 'Ready' && <Button size="sm" variant="ghost" onClick={() => serve(it)}>Served</Button>}
                    {it.status === 'Pending' && <Button size="sm" variant="ghost" onClick={() => removeItem(it)}>Remove</Button>}
                  </span>
                </div>
              ))}
            </div>
          )}

          {cart.length > 0 && (
            <div className="card card-body" style={{ background: 'var(--surface-2)', marginBottom: 12 }}>
              <div className="row between" style={{ marginBottom: 6 }}><strong>New items</strong><Button size="sm" variant="ghost" onClick={() => setCart([])}>Clear</Button></div>
              {cart.map((c, i) => (
                <div key={c.menuItemId} className="row between" style={{ padding: '4px 0' }}>
                  <span className="row">
                    <Button size="sm" variant="secondary" onClick={() => setCart((x) => x.map((y, j) => (j === i ? { ...y, quantity: y.quantity - 1 } : y)).filter((y) => y.quantity > 0))}>−</Button>
                    <strong className="mono">{c.quantity}</strong>
                    <Button size="sm" variant="secondary" onClick={() => setCart((x) => x.map((y, j) => (j === i ? { ...y, quantity: y.quantity + 1 } : y)))}>+</Button>
                    {c.name}
                  </span>
                  <span className="mono">{money(c.price * c.quantity)}</span>
                </div>
              ))}
              <Button style={{ width: '100%', marginTop: 8 }} busy={busy} disabled={newOrder?.type === 1 && !newOrder.bookingId} onClick={sendToKitchen}>
                Send to kitchen · {money(cartTotal)}
              </Button>
            </div>
          )}
          {newOrder && !cart.length && <p className="muted small">Tap menu items to add them.</p>}

          {selected && (
            <>
              <dl className="kv">
                <dt>Food</dt><dd>{money(selected.subtotal)}</dd>
                {selected.estimatedDiscount > 0 && <><dt>Discount{selected.discountReason ? ` (${selected.discountReason})` : ''}</dt><dd>−{money(selected.estimatedDiscount)}</dd></>}
                {selected.serviceChargeAccepted && <><dt>Service charge {selected.serviceChargePercent}%</dt><dd>{money(selected.estimatedServiceCharge)}</dd></>}
                <dt>GST {selected.gstRatePercent}%</dt><dd>{money(selected.estimatedGst)}</dd>
                <dt className="total">Total</dt><dd className="total">{money(selected.estimatedTotal)}</dd>
              </dl>
              <div className="row" style={{ marginTop: 12 }}>
                <Button variant="success" onClick={() => setDialog('settle')} disabled={!selected.items.length}>Settle bill</Button>
                <Button variant="secondary" size="sm" onClick={toggleServiceCharge}>{selected.serviceChargeAccepted ? 'Remove service charge' : 'Add service charge'}</Button>
                {can('Restaurant.Discount') && <Button variant="secondary" size="sm" onClick={() => setDialog('discount')}>Discount</Button>}
                <Button variant="ghost" size="sm" onClick={() => setDialog('cancel')}>Cancel order</Button>
              </div>
              <p className="muted small" style={{ marginTop: 8 }}>Service charge is voluntary: add it only if the guest agrees.</p>
            </>
          )}
        </Card>
      </div>

      {dialog === 'settle' && selected && (
        <SettleDialog order={selected} busy={busy} onClose={() => setDialog(null)}
          onSave={async (body, print) => {
            const r = await run(() => api.post(`/restaurant-orders/${selected.id}/settle`, body), (o) => o.invoiceNumber ? `Settled · ${o.invoiceNumber}` : 'Charged to room')
            if (r) {
              setDialog(null); setSelectedId(null); refresh()
              if (print && r.invoiceId) openHtml(`/invoices/${r.invoiceId}/html`, `Invoice ${r.invoiceNumber}`).catch((e) => toast.error(e.message))
            }
          }} />
      )}
      {dialog === 'discount' && selected && (
        <OrderDiscountDialog order={selected} busy={busy} onClose={() => setDialog(null)}
          onSave={async (body) => { if (await run(() => api.put(`/restaurant-orders/${selected.id}/discount`, body), 'Discount updated')) { setDialog(null); refresh() } }} />
      )}
      {dialog === 'cancel' && selected && (
        <CancelDialog busy={busy} onClose={() => setDialog(null)}
          onSave={async (reason) => { if (await run(() => api.post(`/restaurant-orders/${selected.id}/cancel`, { reason }), 'Order cancelled')) { setDialog(null); setSelectedId(null); refresh() } }} />
      )}
      {confirmDialog}
    </>
  )
}

function SettleDialog({ order, busy, onClose, onSave }) {
  const roomService = order.type === 'RoomService'
  const [f, set] = useForm({ mode: order.bookingId ? 0 : 1, paymentMethod: 0, paymentReference: '', billToName: order.guestName || '', billToPhone: '', companyName: '', billToGstin: '', print: true })
  const unserved = order.items.filter((i) => !['Served', 'Cancelled'].includes(i.status)).length
  const body = {
    mode: f.mode,
    paymentMethod: f.mode === 1 ? f.paymentMethod : null,
    paymentReference: f.paymentReference || null,
    billToName: f.billToName || null, billToPhone: f.billToPhone || null,
    companyName: f.companyName || null, billToGstin: f.billToGstin ? f.billToGstin.toUpperCase() : null,
  }
  return (
    <Modal open title={`Settle order #${order.id} · ${money(order.estimatedTotal)}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button variant="success" busy={busy} onClick={() => onSave(body, f.print && f.mode === 1)}>{f.mode === 0 ? 'Charge to room' : 'Take payment & issue invoice'}</Button></>}>
      {unserved > 0 && <div className="alert alert-warn">{unserved} item(s) not served yet. Mark them served, or remove or cancel them, first.</div>}
      <div className="form-grid">
        <Field label="Settle by" span={2}>
          <Select value={f.mode} onChange={(v) => set('mode', v)} numeric options={[
            ...(order.bookingId ? [{ value: 0, label: 'Charge to room (billed at check-out)' }] : []),
            { value: 1, label: 'Pay now (issue invoice)' },
          ]} />
        </Field>
        {f.mode === 1 && <>
          <Field label="Payment method"><Select value={f.paymentMethod} onChange={(v) => set('paymentMethod', v)} options={PaymentMethodOptions} numeric /></Field>
          <Field label="Reference"><Input value={f.paymentReference} onChange={(v) => set('paymentReference', v)} /></Field>
          {!roomService && <>
            <Field label="Bill to name"><Input value={f.billToName} onChange={(v) => set('billToName', v)} /></Field>
            <Field label="Phone"><Input value={f.billToPhone} onChange={(v) => set('billToPhone', v)} /></Field>
            <Field label="Company (B2B)"><Input value={f.companyName} onChange={(v) => set('companyName', v)} /></Field>
            <Field label="GSTIN (B2B)"><Input value={f.billToGstin} onChange={(v) => set('billToGstin', v.toUpperCase())} maxLength={15} /></Field>
          </>}
          <div className="span-2"><label className="checkbox"><input type="checkbox" checked={f.print} onChange={(e) => set('print', e.target.checked)} /><span>Open the invoice to print</span></label></div>
        </>}
      </div>
    </Modal>
  )
}

function OrderDiscountDialog({ order, busy, onClose, onSave }) {
  const [f, set] = useForm({ type: { Percent: 1, Amount: 2 }[order.discountType] || 1, value: order.discountValue || null, reason: order.discountReason || '' })
  return (
    <Modal open title="Bill discount" onClose={onClose}
      footer={<>
        {order.discountType !== 'None' && <Button variant="ghost" onClick={() => onSave({ type: 0, value: 0, reason: null })}>Remove</Button>}
        <Button variant="ghost" onClick={onClose}>Cancel</Button>
        <Button busy={busy} onClick={() => onSave({ ...f, reason: f.reason || null })}>Apply</Button>
      </>}>
      <div className="form-grid">
        <Field label="Type"><Select value={f.type} onChange={(v) => set('type', v)} numeric options={[{ value: 1, label: 'Percent (%)' }, { value: 2, label: 'Amount (₹)' }]} /></Field>
        <Field label={f.type === 1 ? 'Percent' : 'Amount (₹)'}><NumberInput value={f.value} onChange={(v) => set('value', v)} min={0} step="0.01" /></Field>
        <Field label="Reason" span={2}><Input value={f.reason} onChange={(v) => set('reason', v)} placeholder="Regular guest, complaint, complimentary…" /></Field>
      </div>
    </Modal>
  )
}

function CancelDialog({ busy, onClose, onSave }) {
  const [reason, setReason] = useState('')
  return (
    <Modal open title="Cancel order" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Keep order</Button><Button variant="danger" busy={busy} disabled={reason.trim().length < 3} onClick={() => onSave(reason.trim())}>Cancel order</Button></>}>
      <Field label="Reason"><Input value={reason} onChange={setReason} autoFocus placeholder="Guest left, wrong order…" /></Field>
    </Modal>
  )
}
