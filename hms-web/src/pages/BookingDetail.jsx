import { useState } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { api, openHtml } from '../api/client'
import { BookingStatus, BookingStatusTone, PaymentMethod, PaymentMethodOptions, PaymentStatusTone, RoomCategory } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Empty, ErrorBox, Field, Input, Modal, NumberInput, PageHeader, Select, Spinner, Table, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { date, dateTime, money, words } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

export default function BookingDetail() {
  const { id } = useParams()
  const navigate = useNavigate()
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [dialog, setDialog] = useState(null)   // 'payment' | 'refund' | 'discount' | 'charge' | {credit: inv} | {debit: inv}

  const data = useLoad(async () => {
    const [booking, bill, charges, invoices] = await Promise.all([
      api.get(`/bookings/${id}`),
      can('Payments.View') ? api.get(`/bookings/${id}/payments`) : null,
      can('Charges.View') ? api.get(`/bookings/${id}/charges`) : null,
      can('Invoices.View') ? api.get(`/bookings/${id}/invoices`) : null,
    ])
    return { booking, bill, charges, invoices }
  }, [id])

  const refresh = () => data.reload(true)
  const act = async (fn, msg) => { if (await run(fn, msg)) { setDialog(null); refresh() } }

  if (data.loading && !data.data) return <Spinner label="Loading booking" />
  if (data.error && !data.data) return <ErrorBox error={data.error} onRetry={data.reload} />
  const { booking: b, bill, charges, invoices } = data.data

  const status = b.status
  const open = status === 0 || status === 1

  async function checkOut() {
    if (bill && bill.balance > 0) return toast.error(`Collect the outstanding ${money(bill.balance)} before checking out.`)
    if (!(await confirm(`Check out ${b.customerName} from ${b.roomNumber}? Invoices are issued automatically.`, { confirmLabel: 'Check out' }))) return
    act(() => api.post(`/bookings/${id}/check-out`), 'Checked out. Invoice issued.')
  }
  async function cancel() {
    if (!(await confirm(`Cancel booking #${b.id}?`, { confirmLabel: 'Cancel booking', danger: true }))) return
    act(() => api.post(`/bookings/${id}/cancel`), 'Booking cancelled')
  }
  async function remove() {
    if (!(await confirm(`Delete booking #${b.id} permanently? Only bookings with no payments can be deleted.`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/bookings/${id}`), 'Booking deleted')) navigate('/bookings')
  }
  async function deleteCharge(c) {
    if (!(await confirm(`Remove "${c.description}" (${money(c.totalAmount)})?`, { confirmLabel: 'Remove', danger: true }))) return
    act(() => api.del(`/bookings/${id}/charges/${c.id}`), 'Charge removed')
  }
  const uninvoiced = (charges ?? []).filter((c) => !c.isInvoiced)

  return (
    <div className="stack">
      <PageHeader
        title={<span className="row">Booking #{b.id} <Badge tone={BookingStatusTone[status]}>{BookingStatus[status]}</Badge><Badge tone={PaymentStatusTone[b.paymentStatusName]}>{words(b.paymentStatusName)}</Badge></span>}
        subtitle={<><Link to="/bookings">Bookings</Link> · created {dateTime(b.createdOn)}</>}
        actions={<>
          {status === 0 && can('Bookings.Update') && <Button variant="success" busy={busy} onClick={() => act(() => api.post(`/bookings/${id}/check-in`), 'Checked in')}>Check in</Button>}
          {status === 1 && can('Bookings.Update') && <Button busy={busy} onClick={checkOut}>Check out</Button>}
          {open && can('Bookings.Discount') && <Button variant="secondary" onClick={() => setDialog('discount')}>Discount</Button>}
          {status === 0 && can('Bookings.Update') && <Button variant="secondary" onClick={cancel}>Cancel</Button>}
          {status !== 1 && can('Bookings.Delete') && <Button variant="ghost" onClick={remove}>Delete</Button>}
        </>}
      />
      <ErrorBox error={data.error} onRetry={data.reload} />

      <div className="grid-3">
        <Card title="Guest">
          <p><strong>{b.customerName}</strong></p>
          <p className="muted">{b.customerPhone}</p>
        </Card>
        <Card title="Stay">
          <p><strong>{b.roomNumber}</strong> <span className="muted">· {RoomCategory[b.roomCategory]}</span></p>
          <p>{date(b.checkIn)} → {date(b.checkOut)}</p>
          <p className="muted">{b.nights} night(s) · {b.guests} guest(s)</p>
          {b.checkedInAt && <p className="muted small">In: {dateTime(b.checkedInAt)}</p>}
          {b.checkedOutAt && <p className="muted small">Out: {dateTime(b.checkedOutAt)}</p>}
          {b.notes && <p className="small">📝 {b.notes}</p>}
        </Card>
        <Card title="Balance">
          <div className="stat-value" style={{ color: b.balance > 0 ? 'var(--danger)' : b.balance < 0 ? 'var(--warning)' : 'var(--success)' }}>
            {b.balance < 0 ? `Refund ${money(-b.balance)}` : money(b.balance)}
          </div>
          <p className="muted">Paid {money(b.amountPaid)} of {money(b.netTotal)}</p>
          <div className="row" style={{ marginTop: 8 }}>
            {can('Payments.Create') && status !== 3 && b.balance > 0 && <Button size="sm" onClick={() => setDialog('payment')}>Take payment</Button>}
            {can('Payments.Refund') && b.amountPaid > 0 && <Button size="sm" variant="secondary" onClick={() => setDialog('refund')}>Refund</Button>}
          </div>
        </Card>
      </div>

      <div className="grid-2">
        {bill && (
          <Card title="Bill">
            <dl className="kv">
              <dt>{money(bill.ratePerNight)} × {bill.nights} night(s)</dt><dd>{money(bill.subtotal)}</dd>
              {bill.discountAmount > 0 && <><dt>Discount{bill.discountReason ? ` (${bill.discountReason})` : ''}</dt><dd>−{money(bill.discountAmount)}</dd></>}
              <dt>Taxable value</dt><dd>{money(bill.taxableAmount)}</dd>
              <dt>CGST {bill.gstRatePercent / 2}%</dt><dd>{money(bill.cgstAmount)}</dd>
              <dt>SGST {bill.gstRatePercent / 2}%</dt><dd>{money(bill.sgstAmount)}</dd>
              <dt><strong>Room total</strong></dt><dd><strong>{money(bill.totalAmount)}</strong></dd>
              {bill.chargesAmount > 0 && <><dt>Extra charges</dt><dd>{money(bill.chargesAmount)}</dd></>}
              {bill.debitedAmount > 0 && <><dt>Debit notes</dt><dd>+{money(bill.debitedAmount)}</dd></>}
              {bill.creditedAmount > 0 && <><dt>Credit notes</dt><dd>−{money(bill.creditedAmount)}</dd></>}
              <dt className="total">Grand total</dt><dd className="total">{money(bill.netTotal)}</dd>
              <dt>Paid</dt><dd>{money(bill.amountPaid)}</dd>
              <dt><strong>{bill.balance < 0 ? 'Refund due' : 'Balance due'}</strong></dt><dd><strong>{money(Math.abs(bill.balance))}</strong></dd>
            </dl>
          </Card>
        )}
        {bill && (
          <Card title="Payments" padded={false}>
            <Table rows={bill.payments} empty="No payments yet." columns={[
              { key: 'paidOn', label: 'When', render: (p) => dateTime(p.paidOn) },
              { key: 'type', label: 'Type', render: (p) => p.type === 1 ? <Badge tone="purple">Refund</Badge> : <Badge tone="green">Payment</Badge> },
              { key: 'method', label: 'Method', render: (p) => <div>{PaymentMethod[p.method]}{p.reference && <div className="muted small">{p.reference}</div>}</div> },
              { key: 'amount', label: 'Amount', align: 'right', render: (p) => money(p.amount) },
            ]} />
          </Card>
        )}
      </div>

      {charges && (
        <Card title="Extra charges" padded={false} actions={<>
          {can('Invoices.Create') && uninvoiced.length > 0 && status !== 3 && <Button size="sm" variant="secondary" busy={busy} onClick={() => act(() => api.post(`/bookings/${id}/charge-invoices`), "Charge invoices issued")}>Invoice charges now</Button>}
          {can('Charges.Create') && status === 1 && <Button size="sm" onClick={() => setDialog('charge')}><Icon name="plus" size={14} />Post charge</Button>}
        </>}>
          <Table rows={charges} empty={status === 1 ? 'No charges yet. Restaurant, laundry, spa and damage charges appear here.' : 'No charges.'} columns={[
            { key: 'chargeDate', label: 'Date', render: (c) => date(c.chargeDate) },
            { key: 'typeName', label: 'Type', render: (c) => <Badge tone="blue">{c.typeName}</Badge> },
            { key: 'description', label: 'Description', render: (c) => <div>{c.description}<div className="muted small">{c.quantity} × {money(c.unitPrice)}</div></div> },
            { key: 'gst', label: 'GST', render: (c) => `${c.gstRatePercent}%` },
            { key: 'totalAmount', label: 'Total', align: 'right', render: (c) => money(c.totalAmount) },
            { key: 'inv', label: '', align: 'right', render: (c) => c.isInvoiced ? <Badge>Invoiced</Badge> : can('Charges.Delete') && !c.restaurantOrderId && <Button size="sm" variant="ghost" onClick={() => deleteCharge(c)}>Remove</Button> },
          ]} />
        </Card>
      )}

      {invoices && (
        <Card title="Invoices" padded={false} actions={
          // Check-out issues the room invoice; this covers bookings checked out before the hotel's GST details were set
          status === 2 && can('Invoices.Create') && !invoices.some((i) => i.kind === 0) &&
            <Button size="sm" busy={busy} onClick={() => act(() => api.post(`/bookings/${id}/invoice`), (r) => `Invoice ${r.invoiceNumber} issued`)}>Issue room invoice</Button>
        }>
          {!invoices.length ? <Empty>Invoices are issued at check-out.</Empty> : invoices.map((inv) => (
            <div key={inv.id} className="card-body" style={{ borderBottom: '1px solid var(--border)' }}>
              <div className="row between">
                <div>
                  <strong>{inv.invoiceNumber}</strong> <Badge tone={inv.kind === 0 ? 'blue' : 'purple'}>{inv.kind === 0 ? 'Room' : inv.chargeType}</Badge>{inv.billToGstin && <Badge tone="green">B2B</Badge>}
                  <div className="muted small">{date(inv.invoiceDate)} · taxable {money(inv.taxableAmount)} · GST {inv.gstRatePercent}% · billed to {inv.billToName}</div>
                </div>
                <div className="row">
                  <strong>{money(inv.totalAmount)}</strong>
                  <Button size="sm" variant="secondary" onClick={() => openHtml(`/invoices/${inv.id}/html`, `Invoice ${inv.invoiceNumber}`).catch((e) => toast.error(e.message))}><Icon name="printer" size={14} />Print</Button>
                  {can('Invoices.CreditNote') && <Button size="sm" variant="ghost" onClick={() => setDialog({ credit: inv })}>Credit note</Button>}
                  {can('Invoices.DebitNote') && <Button size="sm" variant="ghost" onClick={() => setDialog({ debit: inv })}>Debit note</Button>}
                </div>
              </div>
              {[...(inv.creditNotes ?? []).map((n) => ({ ...n, kind: 'credit', number: n.creditNoteNumber, d: n.creditNoteDate })),
                ...(inv.debitNotes ?? []).map((n) => ({ ...n, kind: 'debit', number: n.debitNoteNumber, d: n.debitNoteDate }))].map((n) => (
                <div key={n.kind + n.id} className="row between small" style={{ marginTop: 8, paddingLeft: 12, borderLeft: `3px solid ${n.kind === 'credit' ? 'var(--warning)' : 'var(--primary)'}` }}>
                  <span><strong>{n.number}</strong> · {date(n.d)} · {n.reason}</span>
                  <span className="row">
                    {n.kind === 'credit' ? '−' : '+'}{money(n.totalAmount)}
                    <Button size="sm" variant="ghost" onClick={() => openHtml(`/${n.kind}-notes/${n.id}/html`, `${n.kind === "credit" ? "Credit" : "Debit"} note ${n.number}`).catch((e) => toast.error(e.message))}>Print</Button>
                  </span>
                </div>
              ))}
            </div>
          ))}
        </Card>
      )}

      {(dialog === 'payment' || dialog === 'refund') && (
        <PaymentDialog refund={dialog === 'refund'} suggested={dialog === 'refund' ? Math.max(0, -b.balance) : Math.max(0, b.balance)} busy={busy} onClose={() => setDialog(null)}
          onSave={(body) => act(() => api.post(`/bookings/${id}/${dialog === 'refund' ? 'refunds' : 'payments'}`, body), dialog === 'refund' ? 'Refund recorded' : 'Payment recorded')} />
      )}
      {dialog === 'discount' && (
        <DiscountDialog current={b} busy={busy} onClose={() => setDialog(null)} onSave={(body) => act(() => api.put(`/bookings/${id}/discount`, body), 'Discount updated')} />
      )}
      {dialog === 'charge' && (
        <ChargeDialog busy={busy} onClose={() => setDialog(null)} onSave={(body) => act(() => api.post(`/bookings/${id}/charges`, body), 'Charge posted')} />
      )}
      {dialog?.credit && (
        <NoteDialog kind="credit" invoice={dialog.credit} busy={busy} onClose={() => setDialog(null)}
          onSave={(body) => act(() => api.post(`/invoices/${dialog.credit.id}/credit-notes`, body), (r) => `Credit note ${r.creditNote.creditNoteNumber} issued`)} />
      )}
      {dialog?.debit && (
        <NoteDialog kind="debit" invoice={dialog.debit} busy={busy} onClose={() => setDialog(null)}
          onSave={(body) => act(() => api.post(`/invoices/${dialog.debit.id}/debit-notes`, body), (r) => `Debit note ${r.debitNote.debitNoteNumber} issued`)} />
      )}
      {confirmDialog}
    </div>
  )
}

function PaymentDialog({ refund, suggested, busy, onClose, onSave }) {
  const [f, set] = useForm({ amount: suggested || null, method: 0, reference: '', notes: '' })
  return (
    <Modal open title={refund ? 'Record refund' : 'Take payment'} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!f.amount} onClick={() => onSave({ ...f, reference: f.reference || null, notes: f.notes || null })}>{refund ? 'Refund' : 'Record payment'}</Button></>}>
      <div className="form-grid">
        <Field label="Amount (₹)"><NumberInput value={f.amount} onChange={(v) => set('amount', v)} min={0.01} step="0.01" autoFocus /></Field>
        <Field label="Method"><Select value={f.method} onChange={(v) => set('method', v)} options={PaymentMethodOptions} numeric /></Field>
        <Field label="Reference" hint="UPI / card / bank reference"><Input value={f.reference} onChange={(v) => set('reference', v)} /></Field>
        <Field label="Notes"><Input value={f.notes} onChange={(v) => set('notes', v)} /></Field>
      </div>
    </Modal>
  )
}

function DiscountDialog({ current, busy, onClose, onSave }) {
  const [f, set] = useForm({ type: current.discountType || 1, value: current.discountValue || null, reason: current.discountReason || '' })
  return (
    <Modal open title="Booking discount" onClose={onClose}
      footer={<>
        {current.discountType > 0 && <Button variant="ghost" onClick={() => onSave({ type: 0, value: 0, reason: null })}>Remove discount</Button>}
        <Button variant="ghost" onClick={onClose}>Cancel</Button>
        <Button busy={busy} onClick={() => onSave({ ...f, reason: f.reason || null })}>Apply</Button>
      </>}>
      <div className="form-grid">
        <Field label="Type"><Select value={f.type} onChange={(v) => set('type', v)} options={[{ value: 1, label: 'Percent (%)' }, { value: 2, label: 'Amount (₹)' }]} numeric /></Field>
        <Field label={f.type === 1 ? 'Percent' : 'Amount (₹)'}><NumberInput value={f.value} onChange={(v) => set('value', v)} min={0} step="0.01" /></Field>
        <Field label="Reason" span={2} hint="Required. GST is recalculated on the discounted rate, which can move the room to a lower slab."><Input value={f.reason} onChange={(v) => set('reason', v)} /></Field>
      </div>
    </Modal>
  )
}

function ChargeDialog({ busy, onClose, onSave }) {
  const types = useLoad(() => api.get('/charge-types'))
  const [f, set] = useForm({ type: '', description: '', quantity: 1, unitPrice: null })
  const t = types.data?.find((x) => x.code === f.type)
  return (
    <Modal open title="Post a charge to the room" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!f.type || !f.unitPrice} onClick={() => onSave(f)}>Post charge</Button></>}>
      {types.loading ? <Spinner /> : (
        <div className="form-grid">
          <Field label="Type" span={2}>
            <Select value={f.type} onChange={(v) => set('type', v)} placeholder="Choose…" options={(types.data ?? []).map((x) => ({ value: x.code, label: `${x.name} (GST ${x.ratePercent}%)` }))} />
          </Field>
          <Field label="Description" span={2}><Input value={f.description} onChange={(v) => set('description', v)} placeholder="3 shirts dry-clean, broken lamp…" /></Field>
          <Field label="Quantity"><NumberInput value={f.quantity} onChange={(v) => set('quantity', v)} min={1} /></Field>
          <Field label="Unit price before GST (₹)"><NumberInput value={f.unitPrice} onChange={(v) => set('unitPrice', v)} min={0.01} step="0.01" /></Field>
          {t && f.unitPrice > 0 && (
            <p className="span-2 muted">Total with GST: <strong>{money(f.quantity * f.unitPrice * (1 + t.ratePercent / 100))}</strong>, billed on its own {t.invoicePrefix} invoice.</p>
          )}
        </div>
      )}
    </Modal>
  )
}

function NoteDialog({ kind, invoice, busy, onClose, onSave }) {
  const credit = kind === 'credit'
  const [f, set] = useForm({ amount: null, reason: '', settle: false, method: 0, reference: '' })
  const body = credit
    ? { amount: f.amount, reason: f.reason, refund: f.settle ? { method: f.method, reference: f.reference || null } : null }
    : { taxableAmount: f.amount, reason: f.reason, payment: f.settle ? { method: f.method, reference: f.reference || null } : null }
  return (
    <Modal open title={`${credit ? 'Credit' : 'Debit'} note on ${invoice.invoiceNumber}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!f.amount || f.reason.length < 5} onClick={() => onSave(body)}>Issue {kind} note</Button></>}>
      <p className="muted">
        {credit
          ? `Reduces what the guest owes on this invoice (total ${money(invoice.totalAmount)}), including its GST. Enter the amount including GST.`
          : `Adds to this invoice at its GST rate (${invoice.gstRatePercent}%). Enter the extra amount before GST.`}
      </p>
      <div className="form-grid">
        <Field label={credit ? 'Amount incl. GST (₹)' : 'Taxable amount (₹)'}><NumberInput value={f.amount} onChange={(v) => set('amount', v)} min={0.01} step="0.01" autoFocus /></Field>
        <Field label="Reason" hint="At least 5 characters"><Input value={f.reason} onChange={(v) => set('reason', v)} /></Field>
        <div className="span-2">
          <label className="checkbox"><input type="checkbox" checked={f.settle} onChange={(e) => set('settle', e.target.checked)} />
            <span>{credit ? 'Refund this amount to the guest now' : 'Guest pays this amount now'}</span></label>
        </div>
        {f.settle && <>
          <Field label="Method"><Select value={f.method} onChange={(v) => set('method', v)} options={PaymentMethodOptions} numeric /></Field>
          <Field label="Reference"><Input value={f.reference} onChange={(v) => set('reference', v)} /></Field>
        </>}
      </div>
    </Modal>
  )
}
