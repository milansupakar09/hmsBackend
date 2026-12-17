import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { api, openHtml, qs } from '../api/client'
import { PaymentMethod } from '../api/enums'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, ErrorBox, Field, Input, PageHeader, Select, Spinner, Stat, Table, Tabs, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { date, dateTime, isoDate, money, words } from '../lib/format'
import { useLoad } from '../lib/hooks'

export default function Invoices() {
  const { can } = useAuth()
  const [tab, setTab] = useState('invoices')
  const today = isoDate()
  const [range, setRange] = useState({ from: today.slice(0, 8) + '01', to: today })
  const tabs = [{ value: 'invoices', label: 'Invoices' }, ...(can('Payments.View') ? [{ value: 'payments', label: 'Collections' }] : [])]

  return (
    <div className="stack">
      <PageHeader title="Invoices & collections" subtitle="Tax invoices, credit/debit notes and money received" />
      <Tabs tabs={tabs} value={tab} onChange={setTab} />
      <div className="toolbar">
        <Field label="From"><Input type="date" value={range.from} onChange={(v) => setRange((r) => ({ ...r, from: v }))} /></Field>
        <Field label="To"><Input type="date" value={range.to} onChange={(v) => setRange((r) => ({ ...r, to: v }))} /></Field>
      </div>
      {tab === 'invoices' ? <InvoiceReport range={range} /> : <Collections range={range} />}
    </div>
  )
}

function InvoiceReport({ range }) {
  const toast = useToast()
  const navigate = useNavigate()
  const [b2b, setB2b] = useState('')
  const r = useLoad(() => api.get('/invoices' + qs({ ...range, b2b })), [range.from, range.to, b2b])
  const d = r.data
  const print = (path, title) => openHtml(path, title).catch((e) => toast.error(e.message))

  return (
    <div className="stack">
      <ErrorBox error={r.error} onRetry={r.reload} />
      {r.loading && !d ? <Spinner /> : d && (
        <>
          <div className="stats">
            <Stat label="Invoices" value={d.count} />
            <Stat label="Taxable value" value={money(d.taxableAmount)} />
            <Stat label="CGST + SGST" value={money(d.cgstAmount + d.sgstAmount)} />
            <Stat label="Invoiced (incl. GST)" value={money(d.totalAmount)} tone="green" />
            <Stat label="Credit notes" value={`−${money(d.creditNotes?.totalAmount ?? 0)}`} hint={`${d.creditNotes?.count ?? 0} notes`} tone="amber" />
            <Stat label="Debit notes" value={`+${money(d.debitNotes?.totalAmount ?? 0)}`} hint={`${d.debitNotes?.count ?? 0} notes`} />
          </div>
          <Card padded={false} title="Invoices" actions={
            <Select value={b2b} onChange={(v) => setB2b(v ?? '')} placeholder="B2B and B2C" options={[{ value: 'true', label: 'B2B only' }, { value: 'false', label: 'B2C only' }]} />
          }>
            <Table rows={d.invoices} empty="No invoices in this period." columns={[
              { key: 'invoiceNumber', label: 'Number', render: (i) => <strong>{i.invoiceNumber}</strong> },
              { key: 'invoiceDate', label: 'Date', render: (i) => date(i.invoiceDate) },
              { key: 'kind', label: 'For', render: (i) => <Badge tone={i.kind === 0 ? 'blue' : 'purple'}>{i.kind === 0 ? 'Room' : i.chargeType}</Badge> },
              { key: 'billToName', label: 'Billed to', render: (i) => <div>{i.billToName}{i.billToGstin && <div className="muted small">{i.billToGstin}</div>}</div> },
              { key: 'gst', label: 'GST', render: (i) => `${i.gstRatePercent}%` },
              { key: 'taxableAmount', label: 'Taxable', align: 'right', render: (i) => money(i.taxableAmount) },
              { key: 'totalAmount', label: 'Total', align: 'right', render: (i) => <strong>{money(i.totalAmount)}</strong> },
              {
                key: 'a', label: '', align: 'right', render: (i) => (
                  <div className="row" style={{ justifyContent: 'flex-end' }}>
                    {i.bookingId && <Button size="sm" variant="ghost" onClick={() => navigate(`/bookings/${i.bookingId}`)}>Booking</Button>}
                    <Button size="sm" variant="secondary" onClick={() => print(`/invoices/${i.id}/html`, `Invoice ${i.invoiceNumber}`)}><Icon name="printer" size={14} />Print</Button>
                  </div>
                ),
              },
            ]} />
          </Card>
          {d.byRate?.length > 0 && (
            <Card padded={false} title="By GST rate">
              <Table rowKey="sacCode" rows={d.byRate.map((x) => ({ ...x, id: `${x.sacCode}-${x.gstRatePercent}` }))} columns={[
                { key: 'sacCode', label: 'SAC' },
                { key: 'gstRatePercent', label: 'Rate', render: (x) => `${x.gstRatePercent}%` },
                { key: 'taxableAmount', label: 'Taxable', align: 'right', render: (x) => money(x.taxableAmount) },
                { key: 'cgstAmount', label: 'CGST', align: 'right', render: (x) => money(x.cgstAmount) },
                { key: 'sgstAmount', label: 'SGST', align: 'right', render: (x) => money(x.sgstAmount) },
              ]} />
            </Card>
          )}
        </>
      )}
    </div>
  )
}

function Collections({ range }) {
  const r = useLoad(() => api.get('/payments' + qs(range)), [range.from, range.to])
  const d = r.data
  return (
    <div className="stack">
      <ErrorBox error={r.error} onRetry={r.reload} />
      {r.loading && !d ? <Spinner /> : d && (
        <>
          <div className="stats">
            <Stat label="Received" value={money(d.totalReceived)} tone="green" />
            <Stat label="Refunded" value={money(d.totalRefunded)} tone="amber" />
            <Stat label="Net collected" value={money(d.net)} tone="blue" />
            {Object.entries(d.netByMethod ?? {}).map(([k, v]) => <Stat key={k} label={words(k === 'Upi' ? 'UPI' : k)} value={money(v)} />)}
          </div>
          <Card padded={false} title={`${d.payments.length} transactions`}>
            <Table rows={d.payments} empty="No payments in this period." columns={[
              { key: 'paidOn', label: 'When', render: (p) => dateTime(p.paidOn) },
              { key: 'bookingId', label: 'Booking', render: (p) => `#${p.bookingId}` },
              { key: 'type', label: 'Type', render: (p) => p.type === 1 ? <Badge tone="purple">Refund</Badge> : <Badge tone="green">Payment</Badge> },
              { key: 'method', label: 'Method', render: (p) => <div>{PaymentMethod[p.method]}{p.reference && <div className="muted small">{p.reference}</div>}</div> },
              { key: 'recordedBy', label: 'By' },
              { key: 'amount', label: 'Amount', align: 'right', render: (p) => money(p.amount) },
            ]} />
          </Card>
        </>
      )}
    </div>
  )
}
