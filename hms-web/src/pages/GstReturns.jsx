import { useState } from 'react'
import { api, download, qs } from '../api/client'
import { Badge, Button, Card, ErrorBox, Field, Input, PageHeader, Spinner, Stat, Table, Tabs, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { date, money, thisMonth } from '../lib/format'
import { useLoad } from '../lib/hooks'

const CSV = [
  { section: 'b2b', label: 'B2B (4A)' },
  { section: 'b2cs', label: 'B2C small (7)' },
  { section: 'cdnr', label: 'Credit/debit notes (9B)' },
  { section: 'hsn-b2b', label: 'HSN B2B (12)' },
  { section: 'hsn-b2c', label: 'HSN B2C (12)' },
  { section: 'docs', label: 'Documents (13)' },
]

export default function GstReturns() {
  const toast = useToast()
  const [month, setMonth] = useState(thisMonth())
  const [tab, setTab] = useState('gstr3b')
  const r = useLoad(() => api.get('/gst/returns' + qs({ month })), [month])
  const d = r.data

  const csv = (section) => download(`/gst/returns/csv/${section}` + qs({ month }), `${section}-${month}.csv`).catch((e) => toast.error(e.message))
  const heads = (t) => t && <>IGST {money(t.igst)} · CGST {money(t.cgst)} · SGST {money(t.sgst)}</>

  return (
    <div className="stack">
      <PageHeader title="GST returns" subtitle="GSTR-1 tables and GSTR-3B figures, from invoices, notes and purchase bills"
        actions={<Field label="Return period"><Input type="month" value={month} onChange={setMonth} /></Field>} />
      <ErrorBox error={r.error} onRetry={r.reload} />
      {r.loading && !d ? <Spinner /> : d && (
        <>
          <div className={`alert ${d.check.reconciles ? 'alert-info' : 'alert-error'}`}>
            <span>
              {d.check.reconciles ? '✓ GSTR-1 and GSTR-3B reconcile.' : '✗ GSTR-1 and GSTR-3B do not reconcile. Check before filing.'}
              {' '}{d.check.invoices} invoices · {d.check.creditNotes} credit notes · {d.check.debitNotes} debit notes · {date(d.from)} to {date(d.to)}
              {d.gstin && <> · GSTIN {d.gstin}</>}
            </span>
          </div>
          {d.check.warnings?.map((w, i) => <div key={i} className="alert alert-warn">{w}</div>)}

          <Tabs value={tab} onChange={setTab} tabs={[{ value: 'gstr3b', label: 'GSTR-3B' }, { value: 'gstr1', label: 'GSTR-1' }]} />

          {tab === 'gstr3b' ? (
            <div className="stack">
              <div className="stats">
                <Stat label="3.1(a) Taxable outward supplies" value={money(d.gstr3b.outwardTaxableSupplies.taxableValue)} />
                <Stat label="Output CGST" value={money(d.gstr3b.outwardTaxableSupplies.cgst)} />
                <Stat label="Output SGST" value={money(d.gstr3b.outwardTaxableSupplies.sgst)} />
                <Stat label="Net ITC (4C)" value={money(d.gstr3b.itc.netItc4C.total)} tone="green" />
                <Stat label="Payable in cash" value={money(d.gstr3b.taxPayable.payableInCash.total)} tone="red" />
              </div>
              <div className="grid-2">
                <Card title="Table 4: Input tax credit">
                  <dl className="kv">
                    <dt>4A(5) All other ITC</dt><dd>{heads(d.gstr3b.itc.allOtherItc4A5)}</dd>
                    <dt>4B(1) Reversed (rules 38/42/43, 17(5))</dt><dd>{heads(d.gstr3b.itc.reversed4B1.total)}</dd>
                    <dt>4B(2) Reversed (unpaid 180 days)</dt><dd>{heads(d.gstr3b.itc.reversed4B2)}</dd>
                    <dt className="total">4C Net ITC</dt><dd className="total">{heads(d.gstr3b.itc.netItc4C)}</dd>
                    <dt>4D(1) Reclaimed</dt><dd>{heads(d.gstr3b.itc.reclaimed4D1)}</dd>
                    <dt>Rule 42 ratio</dt><dd>{(d.gstr3b.itc.rule42Ratio * 100).toFixed(2)}%</dd>
                  </dl>
                </Card>
                <Card title="Table 6.1: Tax payment">
                  <dl className="kv">
                    <dt>Liability</dt><dd>{heads(d.gstr3b.taxPayable.liability)}</dd>
                    <dt>IGST credit → IGST / CGST / SGST</dt><dd>{money(d.gstr3b.taxPayable.igstCreditUsedForIgst)} / {money(d.gstr3b.taxPayable.igstCreditUsedForCgst)} / {money(d.gstr3b.taxPayable.igstCreditUsedForSgst)}</dd>
                    <dt>CGST credit → CGST</dt><dd>{money(d.gstr3b.taxPayable.cgstCreditUsedForCgst)}</dd>
                    <dt>SGST credit → SGST</dt><dd>{money(d.gstr3b.taxPayable.sgstCreditUsedForSgst)}</dd>
                    <dt className="total">Pay in cash</dt><dd className="total">{heads(d.gstr3b.taxPayable.payableInCash)}</dd>
                    <dt>Credit carried forward</dt><dd>{heads(d.gstr3b.taxPayable.creditCarriedForward)}</dd>
                  </dl>
                </Card>
              </div>
              {d.gstr3b.itc.pendingGstr2b?.length > 0 && (
                <Card title="Bills with ITC not yet claimed" padded={false}>
                  <Table rowKey="purchaseBillId" rows={d.gstr3b.itc.pendingGstr2b} columns={[
                    { key: 'supplier', label: 'Supplier' },
                    { key: 'billNumber', label: 'Bill' },
                    { key: 'billDate', label: 'Date', render: (p) => date(p.billDate) },
                    { key: 'lastMonthToClaim', label: 'Claim by', render: (p) => p.lapsed ? <Badge tone="red">Lapsed</Badge> : p.lastMonthToClaim },
                    { key: 'tax', label: 'Tax', align: 'right', render: (p) => money(p.tax) },
                  ]} />
                </Card>
              )}
              <p className="muted small">{d.gstr3b.note}</p>
            </div>
          ) : (
            <div className="stack">
              <Card title="Download for the GST offline tool" actions={<span className="muted small">CSV per section</span>}>
                <div className="row">{CSV.map((c) => <Button key={c.section} variant="secondary" size="sm" onClick={() => csv(c.section)}><Icon name="download" size={14} />{c.label}</Button>)}</div>
              </Card>
              <Card title={`4A · B2B invoices (${d.gstr1.b2b.length})`} padded={false}>
                <Table rowKey="invoiceNumber" rows={d.gstr1.b2b} empty="No B2B invoices." columns={[
                  { key: 'recipientGstin', label: 'GSTIN' }, { key: 'receiverName', label: 'Name' }, { key: 'invoiceNumber', label: 'Invoice' },
                  { key: 'invoiceDate', label: 'Date', render: (x) => date(x.invoiceDate) }, { key: 'rate', label: 'Rate', render: (x) => `${x.rate}%` },
                  { key: 'taxableValue', label: 'Taxable', align: 'right', render: (x) => money(x.taxableValue) },
                  { key: 'tax', label: 'CGST + SGST', align: 'right', render: (x) => money(x.cgst + x.sgst) },
                ]} />
              </Card>
              <Card title="7 · B2C small" padded={false}>
                <Table rows={d.gstr1.b2cs.map((x, i) => ({ ...x, id: i }))} empty="No B2C supplies." columns={[
                  { key: 'placeOfSupply', label: 'Place of supply' }, { key: 'rate', label: 'Rate', render: (x) => `${x.rate}%` },
                  { key: 'taxableValue', label: 'Taxable', align: 'right', render: (x) => money(x.taxableValue) },
                  { key: 'cgst', label: 'CGST', align: 'right', render: (x) => money(x.cgst) }, { key: 'sgst', label: 'SGST', align: 'right', render: (x) => money(x.sgst) },
                ]} />
              </Card>
              <Card title={`9B · Credit/debit notes to registered (${d.gstr1.cdnr.length})`} padded={false}>
                <Table rowKey="noteNumber" rows={d.gstr1.cdnr} empty="No notes." columns={[
                  { key: 'noteNumber', label: 'Note' }, { key: 'noteType', label: 'Type' }, { key: 'originalInvoiceNumber', label: 'Against' },
                  { key: 'noteDate', label: 'Date', render: (x) => date(x.noteDate) },
                  { key: 'taxableValue', label: 'Taxable', align: 'right', render: (x) => money(x.taxableValue) },
                ]} />
              </Card>
              <Card title="13 · Documents issued" padded={false}>
                <Table rows={d.gstr1.documents.map((x, i) => ({ ...x, id: i }))} empty="No documents." columns={[
                  { key: 'natureOfDocument', label: 'Nature' }, { key: 'series', label: 'Series' }, { key: 'fromNumber', label: 'From' }, { key: 'toNumber', label: 'To' },
                  { key: 'totalNumber', label: 'Count', align: 'right' },
                ]} />
              </Card>
            </div>
          )}
        </>
      )}
    </div>
  )
}
