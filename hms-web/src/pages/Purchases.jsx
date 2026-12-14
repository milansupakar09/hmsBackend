import { useState } from 'react'
import { api, qs } from '../api/client'
import { ItcUsage, ItcUsageOptions, PurchaseCategoryOptions } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Table, Tabs, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { date, isoDate, money, thisMonth } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

export default function Purchases() {
  const [tab, setTab] = useState('bills')
  return (
    <div className="stack">
      <PageHeader title="Purchases & ITC" subtitle="Supplier bills and the input tax credit they carry" />
      <Tabs value={tab} onChange={setTab} tabs={[{ value: 'bills', label: 'Purchase bills' }, { value: 'suppliers', label: 'Suppliers' }]} />
      {tab === 'bills' ? <Bills /> : <Suppliers />}
    </div>
  )
}

const ITC_TONE = { Claimed: 'green', Pending: 'amber', Lapsed: 'red', 'Not eligible': 'gray', Reversed: 'purple' }
const blankLine = { description: '', hsnSac: '', category: 0, usage: 0, taxableAmount: null, gstRatePercent: 18, taxAmount: null }

function Bills() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [filters, setFilters] = useState({ supplierId: null, from: '', to: '', claimed: '', unpaid: '' })
  const [editing, setEditing] = useState(null)
  const [claim, setClaim] = useState(null)
  const bills = useLoad(() => api.get('/purchases' + qs(filters)), [JSON.stringify(filters)])
  const suppliers = useLoad(() => api.get('/suppliers'))
  const setF = (k, v) => setFilters((f) => ({ ...f, [k]: v ?? '' }))

  async function markPaid(b) {
    if (await run(() => api.put(`/purchases/${b.id}/payment`, { paidDate: isoDate() }), `Bill ${b.billNumber} marked paid today`)) bills.reload(true)
  }
  async function remove(b) {
    if (!(await confirm(`Delete bill ${b.billNumber}? Bills with ITC already claimed can't be deleted.`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/purchases/${b.id}`), 'Bill deleted')) bills.reload(true)
  }

  return (
    <>
      <Card padded={false} title={`${bills.data?.length ?? 0} bills`} actions={can('Purchases.Manage') && <Button size="sm" onClick={() => setEditing({})}><Icon name="plus" size={14} />Add bill</Button>}>
        <div className="card-body" style={{ paddingBottom: 0 }}>
          <div className="toolbar">
            <Field label="Supplier"><Select value={filters.supplierId} onChange={(v) => setF('supplierId', v)} placeholder="All" numeric options={(suppliers.data ?? []).map((s) => ({ value: s.id, label: s.name }))} /></Field>
            <Field label="Bill date from"><Input type="date" value={filters.from} onChange={(v) => setF('from', v)} /></Field>
            <Field label="to"><Input type="date" value={filters.to} onChange={(v) => setF('to', v)} /></Field>
            <Field label="ITC"><Select value={filters.claimed} onChange={(v) => setF('claimed', v)} placeholder="All" options={[{ value: 'true', label: 'Claimed' }, { value: 'false', label: 'Not claimed' }]} /></Field>
            <Field label="Payment"><Select value={filters.unpaid} onChange={(v) => setF('unpaid', v)} placeholder="All" options={[{ value: 'true', label: 'Unpaid' }]} /></Field>
          </div>
        </div>
        <ErrorBox error={bills.error} onRetry={bills.reload} />
        {bills.loading && !bills.data ? <Spinner /> : (
          <Table rows={bills.data} empty="No purchase bills." columns={[
            { key: 'billNumber', label: 'Bill', render: (b) => <div><strong>{b.billNumber}</strong><div className="muted small">{date(b.billDate)}</div></div> },
            { key: 'supplierName', label: 'Supplier', render: (b) => <div>{b.supplierName}<div className="muted small">{b.supplierGstin || 'Unregistered'}{b.isInterState && ' · inter-state'}</div></div> },
            { key: 'taxableAmount', label: 'Taxable', align: 'right', render: (b) => money(b.taxableAmount) },
            { key: 'tax', label: 'GST', align: 'right', render: (b) => money(b.igstAmount + b.cgstAmount + b.sgstAmount) },
            { key: 'totalAmount', label: 'Total', align: 'right', render: (b) => <strong>{money(b.totalAmount)}</strong> },
            { key: 'itc', label: 'ITC', render: (b) => <div><Badge tone={ITC_TONE[b.itcStatus] ?? 'gray'}>{b.itcStatus}</Badge>{b.itcClaimMonth && <div className="muted small">{b.itcClaimMonth}</div>}</div> },
            { key: 'paid', label: 'Paid', render: (b) => b.paidDate ? date(b.paidDate) : <div><Badge tone="red">Unpaid</Badge>{b.paymentDeadline && <div className="muted small">by {date(b.paymentDeadline)}</div>}</div> },
            {
              key: 'a', label: '', align: 'right', render: (b) => can('Purchases.Manage') && (
                <div className="row" style={{ justifyContent: 'flex-end' }}>
                  {!b.itcClaimMonth && b.supplierGstin && <Button size="sm" variant="secondary" onClick={() => setClaim(b)}>Claim ITC</Button>}
                  {!b.paidDate && <Button size="sm" variant="ghost" onClick={() => markPaid(b)}>Mark paid</Button>}
                  {!b.itcClaimMonth && <Button size="sm" variant="ghost" onClick={() => setEditing(b)}>Edit</Button>}
                  <Button size="sm" variant="ghost" onClick={() => remove(b)}>Delete</Button>
                </div>
              ),
            },
          ]} />
        )}
      </Card>
      {editing && <BillDialog bill={editing} suppliers={suppliers.data ?? []} busy={busy} onClose={() => setEditing(null)}
        onSave={async (body) => {
          const ok = editing.id ? await run(() => api.put(`/purchases/${editing.id}`, body), 'Bill updated') : await run(() => api.post('/purchases', body), 'Bill added')
          if (ok) { setEditing(null); bills.reload(true) }
        }} />}
      {claim && <ClaimDialog bill={claim} busy={busy} onClose={() => setClaim(null)}
        onSave={async (claimMonth) => { if (await run(() => api.put(`/purchases/${claim.id}/itc`, { claimMonth }), `ITC claimed in ${claimMonth}`)) { setClaim(null); bills.reload(true) } }} />}
      {confirmDialog}
    </>
  )
}

function BillDialog({ bill, suppliers, busy, onClose, onSave }) {
  const [f, set] = useForm({
    supplierId: bill.supplierId ?? null, billNumber: bill.billNumber ?? '', billDate: bill.billDate ?? isoDate(), paidDate: bill.paidDate ?? '', notes: bill.notes ?? '',
    lines: bill.lines?.map((l) => ({ ...l, taxAmount: Math.round((l.igstAmount + l.cgstAmount + l.sgstAmount) * 100) / 100 })) ?? [{ ...blankLine }],
  })
  const setLine = (i, k, v) => set('lines', f.lines.map((l, j) => {
    if (j !== i) return l
    const n = { ...l, [k]: v }
    if (k === 'taxableAmount' || k === 'gstRatePercent') n.taxAmount = n.taxableAmount ? Math.round(n.taxableAmount * n.gstRatePercent) / 100 : null
    return n
  }))
  const total = f.lines.reduce((s, l) => s + (l.taxableAmount || 0) + (l.taxAmount || 0), 0)

  return (
    <Modal open wide title={bill.id ? `Edit bill ${bill.billNumber}` : 'New purchase bill'} onClose={onClose}
      footer={<><span className="muted" style={{ marginRight: 'auto' }}>Bill total {money(total)}</span><Button variant="ghost" onClick={onClose}>Cancel</Button>
        <Button busy={busy} onClick={() => onSave({ ...f, paidDate: f.paidDate || null, notes: f.notes || null, lines: f.lines.map((l) => ({ description: l.description, hsnSac: l.hsnSac || null, category: l.category, usage: l.usage, taxableAmount: l.taxableAmount, gstRatePercent: l.gstRatePercent, taxAmount: l.taxAmount })) })}>Save bill</Button></>}>
      <div className="form-grid">
        <Field label="Supplier"><Select value={f.supplierId} onChange={(v) => set('supplierId', v)} placeholder="Choose…" numeric options={suppliers.filter((s) => s.isActive || s.id === f.supplierId).map((s) => ({ value: s.id, label: `${s.name}${s.gstin ? '' : ' (unregistered)'}` }))} /></Field>
        <Field label="Supplier's bill number"><Input value={f.billNumber} onChange={(v) => set('billNumber', v)} /></Field>
        <Field label="Bill date"><Input type="date" value={f.billDate} max={isoDate()} onChange={(v) => set('billDate', v)} /></Field>
        <Field label="Paid on" hint="ITC is reversed if a bill stays unpaid 180 days"><Input type="date" value={f.paidDate} onChange={(v) => set('paidDate', v)} /></Field>
      </div>
      <h3 style={{ margin: '18px 0 8px' }}>Lines</h3>
      {f.lines.map((l, i) => (
        <div key={i} className="card card-body" style={{ marginBottom: 8, background: 'var(--surface-2)' }}>
          <div className="form-grid" style={{ gridTemplateColumns: 'repeat(4, minmax(0, 1fr))' }}>
            <Field label="Description" span={2}><Input value={l.description} onChange={(v) => setLine(i, 'description', v)} /></Field>
            <Field label="HSN / SAC"><Input value={l.hsnSac} onChange={(v) => setLine(i, 'hsnSac', v)} /></Field>
            <Field label="Category"><Select value={l.category} onChange={(v) => setLine(i, 'category', v)} options={PurchaseCategoryOptions} numeric /></Field>
            <Field label="Used for" span={2}><Select value={l.usage} onChange={(v) => setLine(i, 'usage', v)} options={ItcUsageOptions} numeric /></Field>
            <Field label="Taxable (₹)"><NumberInput value={l.taxableAmount} onChange={(v) => setLine(i, 'taxableAmount', v)} min={0} step="0.01" /></Field>
            <Field label="GST %"><Select value={l.gstRatePercent} onChange={(v) => setLine(i, 'gstRatePercent', v)} numeric options={[0, 5, 12, 18, 28].map((r) => ({ value: r, label: `${r}%` }))} /></Field>
            <Field label="Tax on bill (₹)" hint="As printed; within ₹1 of the rate"><NumberInput value={l.taxAmount} onChange={(v) => setLine(i, 'taxAmount', v)} min={0} step="0.01" /></Field>
            <div style={{ alignSelf: 'end' }}>{f.lines.length > 1 && <Button variant="ghost" size="sm" onClick={() => set('lines', f.lines.filter((_, j) => j !== i))}>Remove line</Button>}</div>
          </div>
        </div>
      ))}
      <Button variant="secondary" size="sm" onClick={() => set('lines', [...f.lines, { ...blankLine }])}><Icon name="plus" size={14} />Add line</Button>
      <Field label="Notes"><Input value={f.notes} onChange={(v) => set('notes', v)} /></Field>
    </Modal>
  )
}

function ClaimDialog({ bill, busy, onClose, onSave }) {
  const billMonth = bill.billDate.slice(0, 7)
  const [month, setMonth] = useState(thisMonth() < billMonth ? billMonth : thisMonth())
  return (
    <Modal open title={`Claim ITC on ${bill.billNumber}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={() => onSave(month)}>Claim</Button></>}>
      <p className="muted">Claim it in the month the bill shows in your GSTR-2B. Lines marked as {ItcUsage[3].toLowerCase()} or for no-ITC supplies are reversed automatically.</p>
      <Field label="Claim in return period"><Input type="month" value={month} min={billMonth} max={thisMonth()} onChange={setMonth} /></Field>
    </Modal>
  )
}

const blankSupplier = { name: '', gstin: '', stateCode: '', address: '', phone: '', email: '', isActive: true }

function Suppliers() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [editing, setEditing] = useState(null)
  const [form, set, setForm] = useForm(blankSupplier)
  const list = useLoad(() => api.get('/suppliers'))

  const open = (s) => { setEditing(s ?? {}); setForm(s ? Object.fromEntries(Object.entries({ ...blankSupplier, ...s }).map(([k, v]) => [k, v ?? ''])) : blankSupplier) }
  async function save() {
    const body = { ...form, gstin: form.gstin ? form.gstin.toUpperCase() : null, address: form.address || null, phone: form.phone || null, email: form.email || null }
    const ok = editing.id ? await run(() => api.put(`/suppliers/${editing.id}`, body), 'Supplier updated') : await run(() => api.post('/suppliers', body), 'Supplier added')
    if (ok) { setEditing(null); list.reload(true) }
  }
  async function remove(s) {
    if (!(await confirm(`Delete ${s.name}? Suppliers with bills can only be deactivated.`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/suppliers/${s.id}`), 'Supplier deleted')) list.reload(true)
  }

  return (
    <Card padded={false} title={`${list.data?.length ?? 0} suppliers`} actions={can('Purchases.Manage') && <Button size="sm" onClick={() => open(null)}><Icon name="plus" size={14} />Add supplier</Button>}>
      <ErrorBox error={list.error} onRetry={list.reload} />
      {list.loading ? <Spinner /> : (
        <Table rows={list.data} empty="No suppliers yet." columns={[
          { key: 'name', label: 'Name', render: (s) => <strong>{s.name}</strong> },
          { key: 'gstin', label: 'GSTIN', render: (s) => s.gstin ? <Badge tone="purple">{s.gstin}</Badge> : <span className="muted">Unregistered{s.stateCode ? ` · state ${s.stateCode}` : ''}</span> },
          { key: 'phone', label: 'Contact', render: (s) => <div>{s.phone || '—'}{s.email && <div className="muted small">{s.email}</div>}</div> },
          { key: 'isActive', label: 'Status', render: (s) => s.isActive ? <Badge tone="green">Active</Badge> : <Badge>Inactive</Badge> },
          { key: 'a', label: '', align: 'right', render: (s) => can('Purchases.Manage') && <div className="row" style={{ justifyContent: 'flex-end' }}><Button size="sm" variant="ghost" onClick={() => open(s)}>Edit</Button><Button size="sm" variant="ghost" onClick={() => remove(s)}>Delete</Button></div> },
        ]} />
      )}
      <Modal open={!!editing} title={editing?.id ? 'Edit supplier' : 'New supplier'} onClose={() => setEditing(null)}
        footer={<><Button variant="ghost" onClick={() => setEditing(null)}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
        <div className="form-grid">
          <Field label="Name" span={2}><Input value={form.name} onChange={(v) => set('name', v)} /></Field>
          <Field label="GSTIN" hint="Leave empty for an unregistered supplier"><Input value={form.gstin} onChange={(v) => { const g = v.toUpperCase(); set("gstin", g); if (/^[0-9]{2}/.test(g)) set("stateCode", g.slice(0, 2)) }} maxLength={15} /></Field>
          <Field label="State code" hint="2 digits, e.g. 27. Filled from the GSTIN"><Input value={form.stateCode} onChange={(v) => set('stateCode', v)} maxLength={2} /></Field>
          <Field label="Phone"><Input value={form.phone} onChange={(v) => set('phone', v)} /></Field>
          <Field label="Email"><Input value={form.email} onChange={(v) => set('email', v)} /></Field>
          <Field label="Address" span={2}><Input value={form.address} onChange={(v) => set('address', v)} /></Field>
          <div className="span-2"><Checkbox checked={form.isActive} onChange={(v) => set('isActive', v)} label="Active" /></div>
        </div>
      </Modal>
      {confirmDialog}
    </Card>
  )
}
