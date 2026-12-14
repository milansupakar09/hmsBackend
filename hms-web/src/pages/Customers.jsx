import { useState } from 'react'
import { api, qs } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, ErrorBox, Field, Input, Modal, PageHeader, Spinner, Table, useConfirm, useForm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { useAction, useLoad } from '../lib/hooks'

const blank = { name: '', phoneNumber: '', email: '', address: '', companyName: '', gstin: '', createLogin: false, username: '', password: '' }

export default function Customers() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [search, setSearch] = useState('')
  const [editing, setEditing] = useState(null)   // null = closed, {} = new, {id...} = edit
  const [form, set, setForm] = useForm(blank)

  const list = useLoad(() => api.get('/customers' + qs({ search })), [search])

  function open(c) {
    setEditing(c ?? {})
    setForm(c ? { ...blank, ...c, email: c.email ?? '', address: c.address ?? '', companyName: c.companyName ?? '', gstin: c.gstin ?? '' } : blank)
  }

  async function save() {
    const body = {
      name: form.name, phoneNumber: form.phoneNumber, email: form.email || null, address: form.address || null,
      companyName: form.companyName || null, gstin: form.gstin ? form.gstin.toUpperCase() : null,
    }
    const ok = editing.id
      ? await run(() => api.put(`/customers/${editing.id}`, body), 'Customer updated')
      : await run(() => api.post('/customers', form.createLogin ? { ...body, login: { username: form.username, password: form.password } } : body), 'Customer added')
    if (ok) { setEditing(null); list.reload(true) }
  }

  async function remove(c) {
    if (!(await confirm(`Delete ${c.name}? Their login (if any) is deleted too.`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/customers/${c.id}`), 'Customer deleted')) list.reload(true)
  }

  const columns = [
    { key: 'name', label: 'Name', render: (c) => <div><strong>{c.name}</strong>{c.companyName && <div className="muted small">{c.companyName}</div>}</div> },
    { key: 'phoneNumber', label: 'Phone' },
    { key: 'email', label: 'Email', render: (c) => c.email || <span className="muted">—</span> },
    { key: 'gstin', label: 'GSTIN', render: (c) => c.gstin ? <Badge tone="purple">{c.gstin}</Badge> : <span className="muted">B2C</span> },
    { key: 'login', label: 'App login', render: (c) => c.userId ? <Badge tone="green">{c.username}</Badge> : <span className="muted">—</span> },
    {
      key: 'actions', label: '', align: 'right', render: (c) => (
        <div className="row" style={{ justifyContent: 'flex-end' }}>
          {can('Customers.Update') && <Button variant="ghost" size="sm" onClick={() => open(c)}>Edit</Button>}
          {can('Customers.Delete') && <Button variant="ghost" size="sm" onClick={() => remove(c)}>Delete</Button>}
        </div>
      ),
    },
  ]

  return (
    <div className="stack">
      <PageHeader title="Customers" subtitle="Guests, walk-ins and business customers"
        actions={can('Customers.Create') && <Button onClick={() => open(null)}><Icon name="plus" />New customer</Button>} />
      <Card padded={false}>
        <div className="card-body" style={{ paddingBottom: 0 }}>
          <div className="toolbar">
            <Field label="Search"><Input placeholder="Name, phone or email" value={search} onChange={setSearch} /></Field>
          </div>
        </div>
        <ErrorBox error={list.error} onRetry={list.reload} />
        {list.loading && !list.data ? <Spinner /> : <Table columns={columns} rows={list.data} empty="No customers found." />}
      </Card>

      <Modal open={!!editing} title={editing?.id ? 'Edit customer' : 'New customer'} onClose={() => setEditing(null)}
        footer={<><Button variant="ghost" onClick={() => setEditing(null)}>Cancel</Button><Button busy={busy} onClick={save}>Save</Button></>}>
        <div className="form-grid">
          <Field label="Name" span={2}><Input value={form.name} onChange={(v) => set('name', v)} /></Field>
          <Field label="Phone"><Input value={form.phoneNumber} onChange={(v) => set('phoneNumber', v)} /></Field>
          <Field label="Email"><Input type="email" value={form.email} onChange={(v) => set('email', v)} /></Field>
          <Field label="Address" span={2}><Input value={form.address} onChange={(v) => set('address', v)} /></Field>
          <Field label="Company (for B2B invoices)"><Input value={form.companyName} onChange={(v) => set('companyName', v)} /></Field>
          <Field label="GSTIN" hint="15 characters, e.g. 27ABCDE1234F1Z5"><Input value={form.gstin} onChange={(v) => set('gstin', v.toUpperCase())} maxLength={15} /></Field>
          {!editing?.id && (
            <>
              <div className="span-2"><Checkbox checked={form.createLogin} onChange={(v) => set('createLogin', v)} label="Create an app login for this guest" /></div>
              {form.createLogin && (
                <>
                  <Field label="Username"><Input value={form.username} onChange={(v) => set('username', v)} /></Field>
                  <Field label="Password" hint="8+ chars, upper, lower, digit, symbol"><Input type="password" value={form.password} onChange={(v) => set('password', v)} /></Field>
                </>
              )}
            </>
          )}
        </div>
      </Modal>
      {confirmDialog}
    </div>
  )
}
