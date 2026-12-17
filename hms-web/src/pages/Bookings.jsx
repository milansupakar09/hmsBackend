import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, qs } from '../api/client'
import { BookingStatus, BookingStatusOptions, BookingStatusTone, PaymentStatusTone, RoomCategory } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Empty, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Table, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { addDays, date, isoDate, money, words } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

export default function Bookings() {
  const { can } = useAuth()
  const navigate = useNavigate()
  const [filters, setFilters] = useState({ status: null, from: isoDate(), to: '' })
  const [creating, setCreating] = useState(false)
  const list = useLoad(() => api.get('/bookings' + qs(filters)), [filters.status, filters.from, filters.to])
  const setF = (k, v) => setFilters((f) => ({ ...f, [k]: v }))

  const columns = [
    { key: 'id', label: '#', render: (b) => <strong>#{b.id}</strong> },
    { key: 'customerName', label: 'Guest', render: (b) => <div>{b.customerName}<div className="muted small">{b.customerPhone}</div></div> },
    { key: 'roomNumber', label: 'Room', render: (b) => <div>{b.roomNumber}<div className="muted small">{RoomCategory[b.roomCategory]}</div></div> },
    { key: 'stay', label: 'Stay', render: (b) => <div>{date(b.checkIn)} → {date(b.checkOut)}<div className="muted small">{b.nights} night(s), {b.guests} guest(s)</div></div> },
    { key: 'status', label: 'Status', render: (b) => <Badge tone={BookingStatusTone[b.status]}>{BookingStatus[b.status]}</Badge> },
    { key: 'pay', label: 'Payment', render: (b) => <Badge tone={PaymentStatusTone[b.paymentStatusName]}>{words(b.paymentStatusName)}</Badge> },
    { key: 'total', label: 'Total', align: 'right', render: (b) => <div>{money(b.netTotal)}{b.balance > 0 && <div className="small" style={{ color: 'var(--danger)' }}>due {money(b.balance)}</div>}</div> },
  ]

  return (
    <div className="stack">
      <PageHeader title="Bookings" subtitle="Reservations, stays and billing"
        actions={can('Bookings.Create') && <Button onClick={() => setCreating(true)}><Icon name="plus" />New booking</Button>} />
      <Card padded={false}>
        <div className="card-body" style={{ paddingBottom: 0 }}>
          <div className="toolbar">
            <Field label="Status"><Select value={filters.status} onChange={(v) => setF('status', v)} options={BookingStatusOptions} placeholder="All" numeric /></Field>
            <Field label="Staying from"><Input type="date" value={filters.from} onChange={(v) => setF('from', v)} /></Field>
            <Field label="to"><Input type="date" value={filters.to} onChange={(v) => setF('to', v)} /></Field>
            <Button variant="ghost" onClick={() => setFilters({ status: null, from: '', to: '' })}>Show all</Button>
          </div>
        </div>
        <ErrorBox error={list.error} onRetry={list.reload} />
        {list.loading && !list.data ? <Spinner /> : <Table columns={columns} rows={list.data} onRowClick={(b) => navigate(`/bookings/${b.id}`)} empty="No bookings match." />}
      </Card>
      {creating && <NewBookingModal onClose={() => setCreating(false)} onCreated={(b) => navigate(`/bookings/${b.id}`)} />}
    </div>
  )
}

// Pick a guest, dates and guests -> see free rooms with their price incl. GST -> book
function NewBookingModal({ onClose, onCreated }) {
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [search, setSearch] = useState('')
  const [customer, setCustomer] = useState(null)
  const [stay, setStay] = useState({ checkIn: isoDate(), checkOut: addDays(isoDate(), 1), guests: 1 })
  const [roomId, setRoomId] = useState(null)
  const [notes, setNotes] = useState('')

  const customers = useLoad(() => (search.length >= 2 ? api.get('/customers' + qs({ search })) : Promise.resolve([])), [search])
  const valid = stay.checkIn && stay.checkOut && stay.checkOut > stay.checkIn && stay.guests > 0
  const rooms = useLoad(() => (valid ? api.get('/bookings/availability' + qs(stay)) : Promise.resolve([])), [stay.checkIn, stay.checkOut, stay.guests])

  async function create() {
    const b = await run(() => api.post('/bookings', { customerId: customer.id, roomId, ...stay, notes: notes || null }), (r) => `Booking #${r.id} confirmed`)
    if (b) onCreated(b)
  }

  return (
    <Modal open wide title="New booking" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!customer || !roomId} onClick={create}>Confirm booking</Button></>}>
      <div className="stack">
        <div>
          <h3 style={{ marginBottom: 8 }}>1. Guest</h3>
          {customer ? (
            <div className="row between card card-body">
              <div><strong>{customer.name}</strong> <span className="muted">{customer.phoneNumber}</span>{customer.companyName && <> · {customer.companyName}</>}</div>
              <Button variant="ghost" size="sm" onClick={() => setCustomer(null)}>Change</Button>
            </div>
          ) : (
            <>
              <Input placeholder="Search guests by name or phone (2+ letters)" value={search} onChange={setSearch} autoFocus />
              {customers.data?.length > 0 && (
                <div className="card" style={{ marginTop: 8, maxHeight: 200, overflowY: 'auto' }}>
                  {customers.data.map((c) => (
                    <button key={c.id} className="menu-item" style={{ width: '100%', border: 0, borderBottom: '1px solid var(--border)', borderRadius: 0 }} onClick={() => setCustomer(c)}>
                      <strong>{c.name}</strong><span className="muted small">{c.phoneNumber}{c.email ? ` · ${c.email}` : ''}</span>
                    </button>
                  ))}
                </div>
              )}
              {search.length >= 2 && customers.data?.length === 0 && <p className="muted small" style={{ marginTop: 6 }}>No match. Add the guest on the Customers page first.</p>}
            </>
          )}
        </div>

        <div>
          <h3 style={{ marginBottom: 8 }}>2. Stay</h3>
          <div className="grid-3">
            <Field label="Check-in"><Input type="date" value={stay.checkIn} min={isoDate()} onChange={(v) => { setStay((s) => ({ ...s, checkIn: v, checkOut: s.checkOut > v ? s.checkOut : addDays(v, 1) })); setRoomId(null) }} /></Field>
            <Field label="Check-out"><Input type="date" value={stay.checkOut} min={addDays(stay.checkIn, 1)} onChange={(v) => { setStay((s) => ({ ...s, checkOut: v })); setRoomId(null) }} /></Field>
            <Field label="Guests"><NumberInput value={stay.guests} min={1} onChange={(v) => { setStay((s) => ({ ...s, guests: v || 1 })); setRoomId(null) }} /></Field>
          </div>
        </div>

        <div>
          <h3 style={{ marginBottom: 8 }}>3. Room</h3>
          {rooms.loading ? <Spinner /> : rooms.error ? <ErrorBox error={rooms.error} /> : !rooms.data?.length ? <Empty>No rooms free for these dates.</Empty> : (
            <Table rowKey="roomId" rows={rooms.data} onRowClick={(r) => setRoomId(r.roomId)} columns={[
              { key: 'pick', label: '', render: (r) => <input type="radio" checked={roomId === r.roomId} onChange={() => setRoomId(r.roomId)} /> },
              { key: 'roomNumber', label: 'Room', render: (r) => <strong>{r.roomNumber}</strong> },
              { key: 'category', label: 'Type', render: (r) => RoomCategory[r.category] },
              { key: 'guestCapacity', label: 'Sleeps', render: (r) => r.guestCapacity ?? '—' },
              { key: 'ready', label: 'Now', render: (r) => r.isReady ? <Badge tone="green">Ready</Badge> : <Badge tone="amber">Cleaning</Badge> },
              { key: 'price', label: 'Per night', align: 'right', render: (r) => money(r.pricePerNight) },
              { key: 'total', label: `Total (${rooms.data[0]?.nights} nights, incl. GST)`, align: 'right', render: (r) => <div><strong>{money(r.totalForStay)}</strong><div className="muted small">GST {r.gstRatePercent}%</div></div> },
            ]} />
          )}
        </div>

        <Field label="Notes (optional)"><Input value={notes} onChange={setNotes} placeholder="Late arrival, extra pillow…" /></Field>
      </div>
    </Modal>
  )
}
