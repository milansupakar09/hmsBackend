import { useState } from 'react'
import { api } from '../api/client'
import { Ventilation, VentilationOptions } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Table, Tabs, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { money } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

// One tab per room kind; each has its own endpoint and extra fields
const KINDS = [
  { key: 'bedrooms', label: 'Bedrooms', extra: [['bedCount', 'Beds'], ['tableCount', 'Tables'], ['chairCount', 'Chairs']] },
  { key: 'meeting-halls', label: 'Meeting halls', extra: [['chairCount', 'Chairs'], ['tableCount', 'Tables'], ['projector', 'Projectors']] },
  { key: 'party-halls', label: 'Party halls', extra: [['chairCount', 'Chairs'], ['tableCount', 'Tables']] },
  { key: 'restaurants', label: 'Restaurants', extra: [['chairCount', 'Chairs'], ['tableCount', 'Tables']], restaurant: true },
  { key: 'rooms', label: 'Offices', extra: [], office: true },
]

const blank = {
  roomNumber: '', ventilationType: null, guestCapacity: null, ledScreen: null, pricePerNight: 0, isActive: true, isReady: true,
  bedCount: null, tableCount: null, chairCount: null, projector: null,
  cuisine: '', opensAt: '', closesAt: '', roomServiceAvailable: true,
}

export default function Rooms() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [tab, setTab] = useState('bedrooms')
  const kind = KINDS.find((k) => k.key === tab)
  const [editing, setEditing] = useState(null)
  const [form, set, setForm] = useForm(blank)

  const list = useLoad(() => api.get('/' + tab), [tab])

  function open(r) {
    setEditing(r ?? {})
    setForm(r ? { ...blank, ...r, cuisine: r.cuisine ?? '', opensAt: r.opensAt?.slice(0, 5) ?? '', closesAt: r.closesAt?.slice(0, 5) ?? '' } : blank)
  }

  function payload(f) {
    const body = {
      roomNumber: f.roomNumber, ventilationType: f.ventilationType, guestCapacity: f.guestCapacity, ledScreen: f.ledScreen,
      pricePerNight: f.pricePerNight ?? 0, isActive: f.isActive, isReady: f.isReady,
    }
    for (const [k] of kind.extra) body[k] = f[k]
    if (kind.restaurant) Object.assign(body, { cuisine: f.cuisine || null, opensAt: f.opensAt || null, closesAt: f.closesAt || null, roomServiceAvailable: f.roomServiceAvailable })
    if (kind.office) body.category = 3
    return body
  }

  async function save() {
    const ok = editing.id
      ? await run(() => api.put(`/${tab}/${editing.id}`, payload(form)), 'Saved')
      : await run(() => api.post(`/${tab}`, payload(form)), 'Added')
    if (ok) { setEditing(null); list.reload(true) }
  }

  async function toggleReady(r) {
    if (await run(() => api.put(`/${tab}/${r.id}`, payload({ ...blank, ...r, isReady: !r.isReady, opensAt: r.opensAt?.slice(0, 5), closesAt: r.closesAt?.slice(0, 5) })), r.isReady ? 'Marked for cleaning' : 'Marked ready'))
      list.reload(true)
  }

  async function remove(r) {
    if (!(await confirm(`Delete ${r.roomNumber}?`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/${tab}/${r.id}`), 'Deleted')) list.reload(true)
  }

  const columns = [
    { key: 'roomNumber', label: kind.restaurant ? 'Name' : 'Room', render: (r) => <strong>{r.roomNumber}</strong> },
    { key: 'guestCapacity', label: 'Capacity', render: (r) => r.guestCapacity ?? '—' },
    ...(kind.restaurant ? [
      { key: 'cuisine', label: 'Cuisine', render: (r) => r.cuisine || '—' },
      { key: 'hours', label: 'Hours', render: (r) => r.opensAt ? `${r.opensAt.slice(0, 5)}–${r.closesAt.slice(0, 5)}` : 'Always open' },
    ] : [
      { key: 'ventilationType', label: 'AC', render: (r) => r.ventilationType === null ? '—' : Ventilation[r.ventilationType] },
      { key: 'pricePerNight', label: 'Price / night', align: 'right', render: (r) => r.pricePerNight > 0 ? money(r.pricePerNight) : <span className="muted">not set</span> },
    ]),
    ...kind.extra.map(([k, l]) => ({ key: k, label: l, render: (r) => r[k] ?? '—' })),
    {
      key: 'state', label: 'Status', render: (r) => !r.isActive ? <Badge>Inactive</Badge> : r.isReady ? <Badge tone="green">Ready</Badge> : <Badge tone="amber">Needs cleaning</Badge>,
    },
    {
      key: 'actions', label: '', align: 'right', render: (r) => can('Rooms.Update') && (
        <div className="row" style={{ justifyContent: 'flex-end' }}>
          {r.isActive && <Button variant="secondary" size="sm" onClick={() => toggleReady(r)}>{r.isReady ? 'Needs cleaning' : 'Mark ready'}</Button>}
          <Button variant="ghost" size="sm" onClick={() => open(r)}>Edit</Button>
          {can('Rooms.Delete') && <Button variant="ghost" size="sm" onClick={() => remove(r)}>Delete</Button>}
        </div>
      ),
    },
  ]

  return (
    <div className="stack">
      <PageHeader title="Rooms & venues" subtitle="Bedrooms, halls, restaurants and offices"
        actions={can('Rooms.Create') && <Button onClick={() => open(null)}><Icon name="plus" />Add {kind.label.toLowerCase().replace(/s$/, '')}</Button>} />
      <Tabs tabs={KINDS.map((k) => ({ value: k.key, label: k.label }))} value={tab} onChange={setTab} />
      <Card padded={false}>
        <ErrorBox error={list.error} onRetry={list.reload} />
        {list.loading && !list.data ? <Spinner /> : <Table columns={columns} rows={list.data} empty={`No ${kind.label.toLowerCase()} yet.`} />}
      </Card>

      <Modal open={!!editing} title={`${editing?.id ? 'Edit' : 'New'} ${kind.label.toLowerCase().replace(/s$/, '')}`} onClose={() => setEditing(null)}
        footer={<><Button variant="ghost" onClick={() => setEditing(null)}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
        <div className="form-grid">
          <Field label={kind.restaurant ? 'Name' : 'Room number'}><Input value={form.roomNumber} onChange={(v) => set('roomNumber', v)} /></Field>
          <Field label="Guest capacity"><NumberInput value={form.guestCapacity} onChange={(v) => set('guestCapacity', v)} min={1} /></Field>
          {!kind.restaurant && (
            <>
              <Field label="Price per night (before GST)" hint="Rooms with no price can't be booked"><NumberInput value={form.pricePerNight} onChange={(v) => set('pricePerNight', v)} min={0} step="0.01" /></Field>
              <Field label="Ventilation"><Select value={form.ventilationType} onChange={(v) => set('ventilationType', v)} options={VentilationOptions} placeholder="—" numeric /></Field>
            </>
          )}
          {kind.extra.map(([k, l]) => (
            <Field key={k} label={l}><NumberInput value={form[k]} onChange={(v) => set(k, v)} min={0} /></Field>
          ))}
          <Field label="LED screens"><NumberInput value={form.ledScreen} onChange={(v) => set('ledScreen', v)} min={0} /></Field>
          {kind.restaurant && (
            <>
              <Field label="Cuisine"><Input value={form.cuisine} onChange={(v) => set('cuisine', v)} /></Field>
              <Field label="Opens at" hint="Leave both empty for always open"><Input type="time" value={form.opensAt} onChange={(v) => set('opensAt', v)} /></Field>
              <Field label="Closes at"><Input type="time" value={form.closesAt} onChange={(v) => set('closesAt', v)} /></Field>
              <div className="span-2"><Checkbox checked={form.roomServiceAvailable} onChange={(v) => set('roomServiceAvailable', v)} label="Room service available" /></div>
            </>
          )}
          <div className="span-2 row">
            <Checkbox checked={form.isActive} onChange={(v) => set('isActive', v)} label="In use" />
            <Checkbox checked={form.isReady} onChange={(v) => set('isReady', v)} label="Ready for guests" />
          </div>
        </div>
      </Modal>
      {confirmDialog}
    </div>
  )
}
