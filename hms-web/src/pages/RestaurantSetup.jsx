import { useEffect, useState } from 'react'
import { api, qs } from '../api/client'
import { PaymentMethod } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, Empty, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Stat, Table, Tabs, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { isoDate, money, number, words } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'
import { MENU_TEMPLATE, readMenuCsv } from '../lib/menuCsv'

export default function RestaurantSetup() {
  const { can } = useAuth()
  const venues = useLoad(() => api.get('/restaurants/venues'))
  const [venueId, setVenueId] = useState(null)
  const [tab, setTab] = useState('menu')
  useEffect(() => { if (!venueId && venues.data?.length) setVenueId(venues.data[0].id) }, [venues.data, venueId])

  if (venues.loading) return <Spinner />
  if (venues.error) return <ErrorBox error={venues.error} onRetry={venues.reload} />
  if (!venues.data?.length) return <Empty>No restaurants yet. Add one under Rooms & venues → Restaurants.</Empty>

  const tabs = [{ value: 'menu', label: 'Menu' }, { value: 'tables', label: 'Tables' }, ...(can('Restaurant.Reports') ? [{ value: 'sales', label: 'Sales report' }] : [])]
  return (
    <div className="stack">
      <PageHeader title="Menu & tables"
        actions={venues.data.length > 1 && <Select value={venueId} onChange={setVenueId} numeric options={venues.data.map((v) => ({ value: v.id, label: v.roomNumber }))} />} />
      <Tabs tabs={tabs} value={tab} onChange={setTab} />
      {venueId && tab === 'menu' && <MenuTab key={venueId} restaurantId={venueId} />}
      {venueId && tab === 'tables' && <TablesTab key={venueId} restaurantId={venueId} />}
      {venueId && tab === 'sales' && <SalesTab key={venueId} restaurantId={venueId} />}
    </div>
  )
}

const blankItem = { name: '', category: '', description: '', price: null, isVeg: true, isAvailable: true, displayOrder: 0 }

function MenuTab({ restaurantId }) {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [editing, setEditing] = useState(null)
  const [importing, setImporting] = useState(false)
  const [form, set, setForm] = useForm(blankItem)
  const menu = useLoad(() => api.get(`/restaurants/${restaurantId}/menu`), [restaurantId])
  const base = `/restaurants/${restaurantId}/menu`

  const open = (m) => { setEditing(m ?? {}); setForm(m ? { ...blankItem, ...m, description: m.description ?? '' } : blankItem) }
  async function save() {
    const body = { ...form, description: form.description || null }
    const ok = editing.id ? await run(() => api.put(`${base}/${editing.id}`, body), 'Item updated') : await run(() => api.post(base, body), 'Item added')
    if (ok) { setEditing(null); menu.reload(true) }
  }
  async function toggle(m) {
    if (await run(() => api.put(`${base}/${m.id}/availability`, { isAvailable: !m.isAvailable }), m.isAvailable ? `${m.name} marked sold out` : `${m.name} available`)) menu.reload(true)
  }
  async function remove(m) {
    if (!(await confirm(`Delete ${m.name}? Items already ordered can't be deleted; mark them sold out instead.`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`${base}/${m.id}`), 'Item deleted')) menu.reload(true)
  }

  const categories = [...new Set((menu.data ?? []).map((m) => m.category))]
  return (
    <Card padded={false} title={`${menu.data?.length ?? 0} items`} actions={can('Restaurant.Menu') && <div className="row"><Button size="sm" variant="secondary" onClick={() => setImporting(true)}>Import CSV</Button><Button size="sm" onClick={() => open(null)}><Icon name="plus" size={14} />Add item</Button></div>}>
      <ErrorBox error={menu.error} onRetry={menu.reload} />
      {menu.loading ? <Spinner /> : (
        <Table rows={menu.data} empty="No menu items yet." columns={[
          { key: 'name', label: 'Item', render: (m) => <div><span className={`veg-dot ${m.isVeg ? 'veg' : 'nonveg'}`} /><strong>{m.name}</strong>{m.description && <div className="muted small">{m.description}</div>}</div> },
          { key: 'category', label: 'Category' },
          { key: 'price', label: 'Price', align: 'right', render: (m) => money(m.price) },
          { key: 'priceWithGst', label: `With GST`, align: 'right', render: (m) => <span>{money(m.priceWithGst)} <span className="muted small">({m.gstRatePercent}%)</span></span> },
          { key: 'isAvailable', label: 'Status', render: (m) => m.isAvailable ? <Badge tone="green">Available</Badge> : <Badge tone="red">Sold out</Badge> },
          {
            key: 'a', label: '', align: 'right', render: (m) => (
              <div className="row" style={{ justifyContent: 'flex-end' }}>
                {can('Restaurant.Kitchen') && <Button size="sm" variant="secondary" onClick={() => toggle(m)}>{m.isAvailable ? 'Sold out' : 'Available'}</Button>}
                {can('Restaurant.Menu') && <><Button size="sm" variant="ghost" onClick={() => open(m)}>Edit</Button><Button size="sm" variant="ghost" onClick={() => remove(m)}>Delete</Button></>}
              </div>
            ),
          },
        ]} />
      )}
      <Modal open={!!editing} title={editing?.id ? 'Edit menu item' : 'New menu item'} onClose={() => setEditing(null)}
        footer={<><Button variant="ghost" onClick={() => setEditing(null)}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
        <div className="form-grid">
          <Field label="Name" span={2}><Input value={form.name} onChange={(v) => set('name', v)} /></Field>
          <Field label="Category"><Input value={form.category} onChange={(v) => set('category', v)} list="menu-cats" placeholder="Starters, Mains…" /></Field>
          <datalist id="menu-cats">{categories.map((c) => <option key={c} value={c} />)}</datalist>
          <Field label="Price before GST (₹)"><NumberInput value={form.price} onChange={(v) => set('price', v)} min={0} step="0.01" /></Field>
          <Field label="Description" span={2}><Input value={form.description} onChange={(v) => set('description', v)} /></Field>
          <Field label="Display order"><NumberInput value={form.displayOrder} onChange={(v) => set('displayOrder', v ?? 0)} /></Field>
          <div className="row" style={{ alignSelf: 'end' }}>
            <Checkbox checked={form.isVeg} onChange={(v) => set('isVeg', v)} label="Vegetarian" />
            <Checkbox checked={form.isAvailable} onChange={(v) => set('isAvailable', v)} label="Available" />
          </div>
        </div>
      </Modal>
      {importing && <ImportMenuDialog restaurantId={restaurantId} onClose={() => setImporting(false)} onDone={() => { setImporting(false); menu.reload(true) }} />}
      {confirmDialog}
    </Card>
  )
}

// Bulk add/update menu items from a CSV file (Excel: File > Save As > CSV UTF-8).
// Rows are checked here first; the API then saves all of them together or none.
function ImportMenuDialog({ restaurantId, onClose, onDone }) {
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [fileName, setFileName] = useState('')
  const [parsed, setParsed] = useState(null)
  const [updateExisting, setUpdateExisting] = useState(true)

  async function pick(file) {
    setParsed(null)
    setFileName(file?.name ?? '')
    if (!file) return
    if (file.size > 2 * 1024 * 1024) { setParsed({ items: [], errors: ['The file is over 2 MB.'] }); return }
    setParsed(readMenuCsv(await file.text()))
  }

  function downloadTemplate() {
    const url = URL.createObjectURL(new Blob([MENU_TEMPLATE], { type: 'text/csv;charset=utf-8' }))
    const a = Object.assign(document.createElement('a'), { href: url, download: 'menu-template.csv' })
    document.body.appendChild(a); a.click(); a.remove()
    setTimeout(() => URL.revokeObjectURL(url), 5000)
  }

  const items = parsed?.items ?? []
  const bad = items.filter((i) => i.problems.length)
  const canImport = items.length > 0 && !bad.length && !parsed.errors.length

  async function doImport() {
    const body = { updateExisting, items: items.map(({ problems, ...i }) => i) }
    const r = await run(() => api.post(`/restaurants/${restaurantId}/menu/import`, body),
      (x) => `Imported: ${x.created} added, ${x.updated} updated${x.skipped ? `, ${x.skipped} already on the menu (left as they were)` : ''}`)
    if (r) onDone()
  }

  return (
    <Modal open wide title="Import menu from CSV" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!canImport} onClick={doImport}>Import {items.length > 0 && `${items.length} item${items.length > 1 ? 's' : ''}`}</Button></>}>
      <div className="stack">
        <p className="muted small">
          Columns: <strong>Name, Category, Price</strong> (before GST) are required; Description, Veg (yes/no), Available (yes/no) and Display order are optional.
          From Excel, use <em>File → Save As → CSV UTF-8</em>.
        </p>
        <div className="row">
          <input type="file" accept=".csv,text/csv" onChange={(e) => pick(e.target.files[0])} />
          <Button size="sm" variant="ghost" onClick={downloadTemplate}>Download template</Button>
        </div>
        <Checkbox checked={updateExisting} onChange={setUpdateExisting} label="Update items that are already on the menu (matched by name). Unticked: leave them as they are." />
        {parsed?.errors.map((e) => <ErrorBox key={e} error={e} />)}
        {items.length > 0 && (
          <>
            <div className="row">
              <Badge tone={bad.length ? 'red' : 'green'}>{bad.length ? `${bad.length} of ${items.length} rows need fixing` : `${items.length} rows ready`}</Badge>
              <span className="muted small">{fileName}</span>
            </div>
            <Table rows={bad.length ? bad : items} rowKey="row" columns={[
              { key: 'row', label: 'Line' },
              { key: 'name', label: 'Item', render: (i) => <span><span className={`veg-dot ${i.isVeg ? 'veg' : 'nonveg'}`} />{i.name}</span> },
              { key: 'category', label: 'Category' },
              { key: 'price', label: 'Price', align: 'right', render: (i) => (Number.isFinite(i.price) ? money(i.price) : '') },
              { key: 'isAvailable', label: 'Status', render: (i) => (i.isAvailable ? 'Available' : 'Sold out') },
              ...(bad.length ? [{ key: 'problems', label: 'Problem', render: (i) => <span style={{ color: 'var(--danger)' }}>{i.problems.join('; ')}</span> }] : []),
            ]} />
            {bad.length > 0 && <p className="muted small">Fix these lines in the file and choose it again. Only rows with problems are shown.</p>}
          </>
        )}
      </div>
    </Modal>
  )
}

function TablesTab({ restaurantId }) {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [editing, setEditing] = useState(null)
  const [form, set, setForm] = useForm({ tableNumber: '', seats: 4, isActive: true })
  const tables = useLoad(() => api.get(`/restaurants/${restaurantId}/tables`), [restaurantId])
  const base = `/restaurants/${restaurantId}/tables`

  const open = (t) => { setEditing(t ?? {}); setForm(t ? { tableNumber: t.tableNumber, seats: t.seats, isActive: t.isActive } : { tableNumber: '', seats: 4, isActive: true }) }
  async function save() {
    const ok = editing.id ? await run(() => api.put(`${base}/${editing.id}`, form), 'Table updated') : await run(() => api.post(base, form), 'Table added')
    if (ok) { setEditing(null); tables.reload(true) }
  }
  async function remove(t) {
    if (!(await confirm(`Delete table ${t.tableNumber}?`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`${base}/${t.id}`), 'Table deleted')) tables.reload(true)
  }

  return (
    <Card padded={false} title={`${tables.data?.length ?? 0} tables`} actions={can('Restaurant.Menu') && <Button size="sm" onClick={() => open(null)}><Icon name="plus" size={14} />Add table</Button>}>
      <ErrorBox error={tables.error} onRetry={tables.reload} />
      {tables.loading ? <Spinner /> : (
        <Table rows={tables.data} empty="No tables yet." columns={[
          { key: 'tableNumber', label: 'Table', render: (t) => <strong>{t.tableNumber}</strong> },
          { key: 'seats', label: 'Seats' },
          { key: 's', label: 'Status', render: (t) => !t.isActive ? <Badge>Off</Badge> : t.isOccupied ? <Badge tone="amber">Occupied · #{t.openOrderId}</Badge> : <Badge tone="green">Free</Badge> },
          { key: 'a', label: '', align: 'right', render: (t) => can('Restaurant.Menu') && <div className="row" style={{ justifyContent: 'flex-end' }}><Button size="sm" variant="ghost" onClick={() => open(t)}>Edit</Button><Button size="sm" variant="ghost" onClick={() => remove(t)}>Delete</Button></div> },
        ]} />
      )}
      <Modal open={!!editing} title={editing?.id ? 'Edit table' : 'New table'} onClose={() => setEditing(null)}
        footer={<><Button variant="ghost" onClick={() => setEditing(null)}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
        <div className="form-grid">
          <Field label="Table number"><Input value={form.tableNumber} onChange={(v) => set('tableNumber', v)} placeholder="T1" /></Field>
          <Field label="Seats"><NumberInput value={form.seats} onChange={(v) => set('seats', v)} min={1} /></Field>
          <div className="span-2"><Checkbox checked={form.isActive} onChange={(v) => set('isActive', v)} label="In use" /></div>
        </div>
      </Modal>
      {confirmDialog}
    </Card>
  )
}

function SalesTab({ restaurantId }) {
  const today = isoDate()
  const [range, setRange] = useState({ from: today.slice(0, 8) + '01', to: today })
  const r = useLoad(() => api.get(`/restaurants/${restaurantId}/sales` + qs(range)), [restaurantId, range.from, range.to])
  const d = r.data
  const dict = (o, label = (k) => words(k)) => Object.entries(o ?? {}).map(([k, v]) => ({ id: k, k: label(k), v }))

  return (
    <div className="stack">
      <div className="toolbar">
        <Field label="From"><Input type="date" value={range.from} onChange={(v) => setRange((x) => ({ ...x, from: v }))} /></Field>
        <Field label="To"><Input type="date" value={range.to} onChange={(v) => setRange((x) => ({ ...x, to: v }))} /></Field>
      </div>
      <ErrorBox error={r.error} onRetry={r.reload} />
      {r.loading ? <Spinner /> : d && (
        <>
          <div className="stats">
            <Stat label="Total sales (incl. GST)" value={money(d.totalAmount)} tone="green" />
            <Stat label="Orders settled" value={d.settledOrders} hint={`${d.cancelledOrders} cancelled`} />
            <Stat label="Covers" value={number(d.covers)} />
            <Stat label="Average order" value={money(d.averageOrderValue)} />
            <Stat label="Discounts" value={money(d.discountAmount)} hint={`on ${d.discountedOrders} orders`} tone="amber" />
            <Stat label="Service charge" value={money(d.serviceChargeAmount)} hint={`on ${d.ordersWithServiceCharge} orders`} />
          </div>
          <div className="grid-3">
            <Card title="By order type" padded={false}><Table rows={dict(d.totalByOrderType)} columns={[{ key: 'k', label: 'Type' }, { key: 'v', label: 'Total', align: 'right', render: (x) => money(x.v) }]} /></Card>
            <Card title="By settlement" padded={false}><Table rows={dict(d.totalBySettlement)} columns={[{ key: 'k', label: 'Settled' }, { key: 'v', label: 'Total', align: 'right', render: (x) => money(x.v) }]} /></Card>
            <Card title="Paid now, by method" padded={false}><Table rows={dict(d.paidNowByMethod, (k) => PaymentMethod[['Cash', 'Card', 'Upi', 'BankTransfer', 'Online'].indexOf(k)] ?? k)} columns={[{ key: 'k', label: 'Method' }, { key: 'v', label: 'Total', align: 'right', render: (x) => money(x.v) }]} /></Card>
          </div>
          <div className="grid-2">
            <Card title="Top items" padded={false}>
              <Table rowKey="name" rows={d.topItems} empty="No sales in this period." columns={[{ key: 'name', label: 'Item' }, { key: 'quantity', label: 'Qty', align: 'right' }, { key: 'amount', label: 'Amount', align: 'right', render: (x) => money(x.amount) }]} />
            </Card>
            <Card title="Tax">
              <dl className="kv">
                <dt>Food</dt><dd>{money(d.foodAmount)}</dd>
                <dt>Discounts</dt><dd>−{money(d.discountAmount)}</dd>
                <dt>Service charge</dt><dd>{money(d.serviceChargeAmount)}</dd>
                <dt>Taxable value</dt><dd>{money(d.taxableAmount)}</dd>
                <dt>CGST</dt><dd>{money(d.cgstAmount)}</dd>
                <dt>SGST</dt><dd>{money(d.sgstAmount)}</dd>
                <dt className="total">Total</dt><dd className="total">{money(d.totalAmount)}</dd>
              </dl>
            </Card>
          </div>
        </>
      )}
    </div>
  )
}
