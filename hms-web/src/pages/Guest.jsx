// Pages for hotel guests who sign in (Customer role): their own stays, bills, invoices,
// booking a room, room service while checked in, and their contact details.
// Everything here uses the API's "my" endpoints, which only ever return the signed-in guest's data.
import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, openHtml, qs } from '../api/client'
import { BookingStatus, BookingStatusTone, KitchenTone, PaymentMethod, PaymentStatusTone, RoomCategory } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Empty, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Spinner, Table, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { addDays, date, dateTime, isoDate, money, words } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

const printDoc = (toast, path, title) => openHtml(path, title).catch((e) => toast.error(e.message))

// ---------------------------------------------------------------- My bookings

export function MyBookings() {
  const navigate = useNavigate()
  const [booking, setBooking] = useState(false)
  const list = useLoad(() => api.get('/bookings/my'))
  const rows = list.data ?? []
  const current = rows.find((b) => b.status === 1)

  return (
    <div className="stack">
      <PageHeader title="My bookings" subtitle="Your stays, bills and invoices"
        actions={<Button onClick={() => setBooking(true)}><Icon name="plus" />Book a room</Button>} />
      {current && (
        <Card>
          <div className="row between">
            <div><strong>You're checked in to {current.roomNumber}</strong><div className="muted">until {date(current.checkOut)}</div></div>
            <Link to="/my/room-service"><Button variant="secondary"><Icon name="utensils" />Order room service</Button></Link>
          </div>
        </Card>
      )}
      <Card padded={false}>
        <ErrorBox error={list.error} onRetry={list.reload} />
        {list.loading && !list.data ? <Spinner /> : (
          <Table rows={rows} empty="No bookings yet." onRowClick={(b) => navigate(`/my/bookings/${b.id}`)} columns={[
            { key: 'id', label: '#', render: (b) => <strong>#{b.id}</strong> },
            { key: 'roomNumber', label: 'Room', render: (b) => <div>{b.roomNumber}<div className="muted small">{RoomCategory[b.roomCategory]}</div></div> },
            { key: 'stay', label: 'Stay', render: (b) => <div>{date(b.checkIn)} → {date(b.checkOut)}<div className="muted small">{b.nights} night(s), {b.guests} guest(s)</div></div> },
            { key: 'status', label: 'Status', render: (b) => <Badge tone={BookingStatusTone[b.status]}>{BookingStatus[b.status]}</Badge> },
            { key: 'pay', label: 'Payment', render: (b) => <Badge tone={PaymentStatusTone[b.paymentStatusName]}>{words(b.paymentStatusName)}</Badge> },
            { key: 'total', label: 'Total', align: 'right', render: (b) => money(b.netTotal) },
          ]} />
        )}
      </Card>
      {booking && <BookRoomModal onClose={() => setBooking(false)} onBooked={() => { setBooking(false); list.reload(true) }} />}
    </div>
  )
}

// Dates and guests -> free rooms with their price incl. GST -> book (POST api/bookings/my)
function BookRoomModal({ onClose, onBooked }) {
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [stay, setStay] = useState({ checkIn: isoDate(), checkOut: addDays(isoDate(), 1), guests: 1 })
  const [roomId, setRoomId] = useState(null)
  const [notes, setNotes] = useState('')
  const valid = stay.checkIn && stay.checkOut && stay.checkOut > stay.checkIn && stay.guests > 0
  const rooms = useLoad(() => (valid ? api.get('/bookings/availability' + qs({ ...stay, category: 0 })) : Promise.resolve([])), [stay.checkIn, stay.checkOut, stay.guests])

  async function book() {
    if (await run(() => api.post('/bookings/my', { roomId, ...stay, notes: notes || null }), (r) => `Booking #${r.id} confirmed`)) onBooked()
  }

  return (
    <Modal open wide title="Book a room" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!roomId} onClick={book}>Confirm booking</Button></>}>
      <div className="stack">
        <div className="grid-3">
          <Field label="Check-in"><Input type="date" value={stay.checkIn} min={isoDate()} onChange={(v) => { setStay((s) => ({ ...s, checkIn: v, checkOut: s.checkOut > v ? s.checkOut : addDays(v, 1) })); setRoomId(null) }} /></Field>
          <Field label="Check-out"><Input type="date" value={stay.checkOut} min={addDays(stay.checkIn, 1)} onChange={(v) => { setStay((s) => ({ ...s, checkOut: v })); setRoomId(null) }} /></Field>
          <Field label="Guests"><NumberInput value={stay.guests} min={1} onChange={(v) => { setStay((s) => ({ ...s, guests: v || 1 })); setRoomId(null) }} /></Field>
        </div>
        {rooms.loading ? <Spinner /> : rooms.error ? <ErrorBox error={rooms.error} /> : !rooms.data?.length ? <Empty>No rooms free for these dates.</Empty> : (
          <Table rowKey="roomId" rows={rooms.data} onRowClick={(r) => setRoomId(r.roomId)} columns={[
            { key: 'pick', label: '', render: (r) => <input type="radio" checked={roomId === r.roomId} onChange={() => setRoomId(r.roomId)} /> },
            { key: 'roomNumber', label: 'Room', render: (r) => <strong>{r.roomNumber}</strong> },
            { key: 'guestCapacity', label: 'Sleeps', render: (r) => r.guestCapacity ?? '—' },
            { key: 'price', label: 'Per night', align: 'right', render: (r) => money(r.pricePerNight) },
            { key: 'total', label: `Total (${rooms.data[0]?.nights} nights, incl. GST)`, align: 'right', render: (r) => <div><strong>{money(r.totalForStay)}</strong><div className="muted small">GST {r.gstRatePercent}%</div></div> },
          ]} />
        )}
        <Field label="Notes (optional)"><Input value={notes} onChange={setNotes} placeholder="Late arrival, extra pillow…" /></Field>
      </div>
    </Modal>
  )
}

// ---------------------------------------------------------------- One booking: bill, charges, invoices

export function MyBooking() {
  const { id } = useParams()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()

  const data = useLoad(async () => {
    const [mine, bill, charges, invoices] = await Promise.all([
      api.get('/bookings/my'),
      api.get(`/bookings/my/${id}/payments`),
      api.get(`/bookings/my/${id}/charges`),
      api.get(`/bookings/my/${id}/invoices`),
    ])
    const booking = mine.find((b) => String(b.id) === String(id))
    if (!booking) throw Object.assign(new Error('Booking not found.'), { status: 404 })
    return { booking, bill, charges, invoices }
  }, [id])

  if (data.loading && !data.data) return <Spinner label="Loading booking" />
  if (data.error && !data.data) return <ErrorBox error={data.error} onRetry={data.reload} />
  const { booking: b, bill, charges, invoices } = data.data

  async function cancel() {
    if (!(await confirm(`Cancel booking #${b.id} for ${b.roomNumber}?`, { confirmLabel: 'Cancel booking', danger: true }))) return
    if (await run(() => api.post(`/bookings/my/${id}/cancel`), 'Booking cancelled')) data.reload(true)
  }

  return (
    <div className="stack">
      <PageHeader
        title={<span className="row">Booking #{b.id} <Badge tone={BookingStatusTone[b.status]}>{BookingStatus[b.status]}</Badge></span>}
        subtitle={<Link to="/my">My bookings</Link>}
        actions={b.status === 0 && b.checkIn >= isoDate() && <Button variant="secondary" busy={busy} onClick={cancel}>Cancel booking</Button>}
      />
      <div className="grid-3">
        <Card title="Stay">
          <p><strong>{b.roomNumber}</strong> <span className="muted">· {RoomCategory[b.roomCategory]}</span></p>
          <p>{date(b.checkIn)} → {date(b.checkOut)}</p>
          <p className="muted">{b.nights} night(s) · {b.guests} guest(s)</p>
          {b.notes && <p className="small">📝 {b.notes}</p>}
        </Card>
        <Card title="Balance">
          <div className="stat-value" style={{ color: b.balance > 0 ? 'var(--danger)' : b.balance < 0 ? 'var(--warning)' : 'var(--success)' }}>
            {b.balance < 0 ? `Refund ${money(-b.balance)}` : money(b.balance)}
          </div>
          <p className="muted">Paid {money(b.amountPaid)} of {money(b.netTotal)}</p>
          <p className="muted small">Pay at the front desk by cash, card or UPI.</p>
        </Card>
        <Card title="Payment">
          <Badge tone={PaymentStatusTone[b.paymentStatusName]}>{words(b.paymentStatusName)}</Badge>
          {b.status === 1 && <p style={{ marginTop: 10 }}><Link to="/my/room-service">Order room service →</Link></p>}
        </Card>
      </div>

      <div className="grid-2">
        <Card title="Bill">
          <dl className="kv">
            <dt>{money(bill.ratePerNight)} × {bill.nights} night(s)</dt><dd>{money(bill.subtotal)}</dd>
            {bill.discountAmount > 0 && <><dt>Discount</dt><dd>−{money(bill.discountAmount)}</dd></>}
            <dt>CGST {bill.gstRatePercent / 2}% + SGST {bill.gstRatePercent / 2}%</dt><dd>{money(bill.cgstAmount + bill.sgstAmount)}</dd>
            <dt><strong>Room total</strong></dt><dd><strong>{money(bill.totalAmount)}</strong></dd>
            {bill.chargesAmount > 0 && <><dt>Extra charges</dt><dd>{money(bill.chargesAmount)}</dd></>}
            {bill.debitedAmount > 0 && <><dt>Debit notes</dt><dd>+{money(bill.debitedAmount)}</dd></>}
            {bill.creditedAmount > 0 && <><dt>Credit notes</dt><dd>−{money(bill.creditedAmount)}</dd></>}
            <dt className="total">Grand total</dt><dd className="total">{money(bill.netTotal)}</dd>
            <dt>Paid</dt><dd>{money(bill.amountPaid)}</dd>
            <dt><strong>{bill.balance < 0 ? 'Refund due' : 'Balance due'}</strong></dt><dd><strong>{money(Math.abs(bill.balance))}</strong></dd>
          </dl>
        </Card>
        <Card title="Payments" padded={false}>
          <Table rows={bill.payments} empty="No payments yet." columns={[
            { key: 'paidOn', label: 'When', render: (p) => dateTime(p.paidOn) },
            { key: 'type', label: 'Type', render: (p) => p.type === 1 ? <Badge tone="purple">Refund</Badge> : <Badge tone="green">Payment</Badge> },
            { key: 'method', label: 'Method', render: (p) => PaymentMethod[p.method] },
            { key: 'amount', label: 'Amount', align: 'right', render: (p) => money(p.amount) },
          ]} />
        </Card>
      </div>

      {charges.length > 0 && (
        <Card title="Extra charges" padded={false}>
          <Table rows={charges} columns={[
            { key: 'chargeDate', label: 'Date', render: (c) => date(c.chargeDate) },
            { key: 'typeName', label: 'Type', render: (c) => <Badge tone="blue">{c.typeName}</Badge> },
            { key: 'description', label: 'Description', render: (c) => <div>{c.description}<div className="muted small">{c.quantity} × {money(c.unitPrice)}</div></div> },
            { key: 'totalAmount', label: 'Total incl. GST', align: 'right', render: (c) => money(c.totalAmount) },
          ]} />
        </Card>
      )}

      <Card title="Invoices" padded={false}>
        {!invoices.length ? <Empty>Your invoices appear here after check-out.</Empty> : invoices.map((inv) => (
          <div key={inv.id} className="card-body" style={{ borderBottom: '1px solid var(--border)' }}>
            <div className="row between">
              <div>
                <strong>{inv.invoiceNumber}</strong> <Badge tone={inv.kind === 0 ? 'blue' : 'purple'}>{inv.kind === 0 ? 'Room' : inv.chargeType}</Badge>
                <div className="muted small">{date(inv.invoiceDate)} · billed to {inv.billToName}</div>
              </div>
              <div className="row">
                <strong>{money(inv.totalAmount)}</strong>
                <Button size="sm" variant="secondary" onClick={() => printDoc(toast, `/bookings/my/invoices/${inv.id}/html`, `Invoice ${inv.invoiceNumber}`)}><Icon name="printer" size={14} />View</Button>
              </div>
            </div>
            {[...(inv.creditNotes ?? []).map((n) => ({ ...n, kind: 'credit', number: n.creditNoteNumber, d: n.creditNoteDate })),
              ...(inv.debitNotes ?? []).map((n) => ({ ...n, kind: 'debit', number: n.debitNoteNumber, d: n.debitNoteDate }))].map((n) => (
              <div key={n.kind + n.id} className="row between small" style={{ marginTop: 8, paddingLeft: 12, borderLeft: `3px solid ${n.kind === 'credit' ? 'var(--warning)' : 'var(--primary)'}` }}>
                <span><strong>{n.number}</strong> · {date(n.d)} · {n.reason}</span>
                <span className="row">
                  {n.kind === 'credit' ? '−' : '+'}{money(n.totalAmount)}
                  <Button size="sm" variant="ghost" onClick={() => printDoc(toast, `/bookings/my/${n.kind}-notes/${n.id}/html`, `${n.kind === 'credit' ? 'Credit' : 'Debit'} note ${n.number}`)}>View</Button>
                </span>
              </div>
            ))}
          </div>
        ))}
      </Card>
      {confirmDialog}
    </div>
  )
}

// ---------------------------------------------------------------- Room service

// The API has no "list my orders" endpoint, so the orders placed from this browser are remembered
// (per user) and their kitchen status is fetched with GET api/restaurant-orders/my/{id}.
const ordersKey = (user) => `hms.myOrders.${user}`
const loadOrderIds = (user) => { try { return JSON.parse(localStorage.getItem(ordersKey(user)) || '[]') } catch { return [] } }

export function RoomService() {
  const { user } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [venueId, setVenueId] = useState(null)
  const [category, setCategory] = useState('All')
  const [cart, setCart] = useState([])
  const [notes, setNotes] = useState('')
  const [orderIds, setOrderIds] = useState(() => loadOrderIds(user))

  const stays = useLoad(() => api.get('/bookings/my'))
  const venues = useLoad(() => api.get('/restaurants/venues'))
  const checkedIn = (stays.data ?? []).find((b) => b.status === 1)
  const roomService = (venues.data ?? []).filter((v) => v.isActive !== false && v.roomServiceAvailable)
  const venue = roomService.find((v) => v.id === venueId) ?? roomService[0]

  const menu = useLoad(() => (venue ? api.get(`/restaurants/${venue.id}/menu`) : Promise.resolve([])), [venue?.id])
  const categories = useMemo(() => ['All', ...new Set((menu.data ?? []).map((m) => m.category))], [menu.data])
  const items = (menu.data ?? []).filter((m) => category === 'All' || m.category === category)
  const orders = useLoad(() => Promise.all(orderIds.slice(0, 5).map((id) => api.get(`/restaurant-orders/my/${id}`).catch(() => null))), [orderIds.join()], { refreshMs: 20000 })

  useEffect(() => { localStorage.setItem(ordersKey(user), JSON.stringify(orderIds.slice(0, 20))) }, [orderIds, user])

  const add = (m) => setCart((c) => {
    const hit = c.find((x) => x.menuItemId === m.id)
    return hit ? c.map((x) => (x === hit ? { ...x, quantity: x.quantity + 1 } : x)) : [...c, { menuItemId: m.id, name: m.name, price: m.priceWithGst, quantity: 1 }]
  })
  const change = (id, d) => setCart((c) => c.map((x) => (x.menuItemId === id ? { ...x, quantity: x.quantity + d } : x)).filter((x) => x.quantity > 0))
  const total = cart.reduce((s, x) => s + x.price * x.quantity, 0)

  async function place() {
    const o = await run(() => api.post('/restaurant-orders/my', {
      restaurantId: venue.id, notes: notes || null,
      items: cart.map(({ menuItemId, quantity }) => ({ menuItemId, quantity })),
    }), 'Order sent to the kitchen. It will be charged to your room.')
    if (o) { setCart([]); setNotes(''); setOrderIds((ids) => [o.id, ...ids]) }
  }

  if (stays.loading && !stays.data) return <Spinner />
  if (!checkedIn) {
    return (
      <div className="stack">
        <PageHeader title="Room service" />
        <Card><Empty>Room service is available while you're checked in.</Empty></Card>
      </div>
    )
  }

  return (
    <div className="stack">
      <PageHeader title="Room service" subtitle={`Delivered to ${checkedIn.roomNumber} and added to your room bill`} />
      <ErrorBox error={venues.error || menu.error} onRetry={() => { venues.reload(); menu.reload() }} />
      {!venues.loading && !roomService.length ? <Card><Empty>No restaurant is taking room-service orders right now.</Empty></Card> : (
        <div className="grid-2" style={{ alignItems: 'start' }}>
          <Card title={roomService.length > 1 ? undefined : venue?.roomNumber} padded={false}>
            <div className="card-body stack">
              {roomService.length > 1 && (
                <div className="row">{roomService.map((v) => <Button key={v.id} size="sm" variant={v.id === venue?.id ? 'primary' : 'secondary'} onClick={() => { setVenueId(v.id); setCategory('All') }}>{v.roomNumber}</Button>)}</div>
              )}
              <div className="row">{categories.map((c) => <Button key={c} size="sm" variant={c === category ? 'primary' : 'ghost'} onClick={() => setCategory(c)}>{c}</Button>)}</div>
              {menu.loading && !menu.data ? <Spinner /> : !items.length ? <Empty>No dishes.</Empty> : (
                <div className="menu-grid">
                  {items.map((m) => (
                    <button key={m.id} className="menu-item" disabled={!m.isAvailable} onClick={() => add(m)} title={m.description || ''}>
                      <span><span className={`veg-dot ${m.isVeg ? 'veg' : 'nonveg'}`} />{m.name}</span>
                      <span className="muted small">{money(m.priceWithGst)} {!m.isAvailable && '· sold out'}</span>
                    </button>
                  ))}
                </div>
              )}
            </div>
          </Card>

          <div className="stack">
            <Card title="Your order">
              {!cart.length ? <Empty>Tap a dish to add it.</Empty> : (
                <div className="stack">
                  {cart.map((x) => (
                    <div key={x.menuItemId} className="row between">
                      <span>{x.name}</span>
                      <span className="row">
                        <Button size="sm" variant="ghost" onClick={() => change(x.menuItemId, -1)}>−</Button>
                        <strong>{x.quantity}</strong>
                        <Button size="sm" variant="ghost" onClick={() => change(x.menuItemId, 1)}>+</Button>
                        <span style={{ minWidth: 80, textAlign: 'right' }}>{money(x.price * x.quantity)}</span>
                      </span>
                    </div>
                  ))}
                  <Field label="Notes for the kitchen"><Input value={notes} onChange={setNotes} placeholder="Less spicy, no onion…" /></Field>
                  <div className="row between"><strong>Estimated total incl. GST</strong><strong>{money(total)}</strong></div>
                  <Button busy={busy} onClick={place}>Place order</Button>
                </div>
              )}
            </Card>
            {orders.data?.some(Boolean) && (
              <Card title="Recent orders">
                <div className="stack">
                  {orders.data.filter(Boolean).map((o) => (
                    <div key={o.id}>
                      <div className="row between"><strong>Order #{o.id} · {o.restaurantName}</strong><Badge tone={o.status === 'Cancelled' ? 'red' : o.status === 'Open' ? 'blue' : 'green'}>{words(o.status)}</Badge></div>
                      {o.items.map((i) => (
                        <div key={i.id} className="row between small"><span>{i.quantity} × {i.name}</span><Badge tone={KitchenTone[i.status]}>{i.status}</Badge></div>
                      ))}
                    </div>
                  ))}
                </div>
              </Card>
            )}
          </div>
        </div>
      )}
    </div>
  )
}

// ---------------------------------------------------------------- My details

export function MyProfile() {
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const me = useLoad(() => api.get('/customers/me'))
  const [f, set, setForm] = useForm(null)

  useEffect(() => {
    if (me.data) setForm({ name: me.data.name, phoneNumber: me.data.phoneNumber, email: me.data.email ?? '', address: me.data.address ?? '', companyName: me.data.companyName ?? '', gstin: me.data.gstin ?? '' })
  }, [me.data, setForm])

  async function save() {
    const body = { ...f, email: f.email || null, address: f.address || null, companyName: f.companyName || null, gstin: f.gstin ? f.gstin.toUpperCase() : null }
    if (await run(() => api.put('/customers/me', body), 'Details saved')) me.reload(true)
  }

  if (me.loading && !me.data) return <Spinner />
  if (me.error && !me.data) return <ErrorBox error={me.error} onRetry={me.reload} />
  if (!f) return <Spinner />
  return (
    <div className="stack">
      <PageHeader title="My details" subtitle="Used on your bookings and invoices" />
      <Card>
        <div className="form-grid">
          <Field label="Name" span={2}><Input value={f.name} onChange={(v) => set('name', v)} /></Field>
          <Field label="Phone"><Input value={f.phoneNumber} onChange={(v) => set('phoneNumber', v)} /></Field>
          <Field label="Email"><Input type="email" value={f.email} onChange={(v) => set('email', v)} /></Field>
          <Field label="Address" span={2}><Input value={f.address} onChange={(v) => set('address', v)} /></Field>
          <Field label="Company (for business invoices)"><Input value={f.companyName} onChange={(v) => set('companyName', v)} /></Field>
          <Field label="GSTIN" hint="Add it to get a B2B invoice and claim input tax credit"><Input value={f.gstin} onChange={(v) => set('gstin', v.toUpperCase())} maxLength={15} /></Field>
        </div>
        <div className="row" style={{ marginTop: 16, justifyContent: 'flex-end' }}><Button busy={busy} onClick={save}>Save</Button></div>
      </Card>
    </div>
  )
}
