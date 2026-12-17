import { useState } from 'react'
import { useNavigate, useOutletContext } from 'react-router-dom'
import { api, qs } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Empty, ErrorBox, Field, Input, Modal, PageHeader, Select, Spinner, Table, Tabs, useToast } from '../components/ui'
import { dateTime } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

const CHANNEL = ['In-app', 'Email', 'SMS']
const STATUS = ['Pending', 'Sending', 'Sent', 'Failed']
const STATUS_TONE = ['amber', 'blue', 'green', 'red']

export default function Notifications() {
  const { can } = useAuth()
  const [tab, setTab] = useState('mine')
  return (
    <div className="stack">
      <PageHeader title="Notifications" />
      {can('Notifications.View') && <Tabs value={tab} onChange={setTab} tabs={[{ value: 'mine', label: 'My inbox' }, { value: 'all', label: 'Delivery log' }]} />}
      {tab === 'mine' ? <Inbox /> : <DeliveryLog />}
    </div>
  )
}

function Inbox() {
  const toast = useToast()
  const navigate = useNavigate()
  const { refreshUnread } = useOutletContext() ?? {}
  const [run] = useAction(toast)
  const list = useLoad(() => api.get('/notifications/my'))
  const unread = (list.data ?? []).filter((n) => !n.isRead).length

  async function open(n) {
    if (!n.isRead) { await run(() => api.post(`/notifications/my/${n.id}/read`)); list.reload(true); refreshUnread?.() }
    if (n.relatedType === 'Booking' && n.relatedId) navigate(`/bookings/${n.relatedId}`)
  }
  async function readAll() {
    if (await run(() => api.post('/notifications/my/read-all'), 'All marked as read')) { list.reload(true); refreshUnread?.() }
  }

  return (
    <Card padded={false} title={`${unread} unread`} actions={unread > 0 && <Button size="sm" variant="secondary" onClick={readAll}>Mark all read</Button>}>
      <ErrorBox error={list.error} onRetry={list.reload} />
      {list.loading ? <Spinner /> : !list.data?.length ? <Empty>You're all caught up.</Empty> : list.data.map((n) => (
        <button key={n.id} onClick={() => open(n)} className="menu-item" style={{ width: '100%', border: 0, borderBottom: '1px solid var(--border)', borderRadius: 0, padding: '12px 16px', background: n.isRead ? 'transparent' : 'var(--primary-soft)' }}>
          <span className="row between">
            <strong>{!n.isRead && '● '}{n.subject}</strong>
            <span className="muted small">{dateTime(n.createdOn)}</span>
          </span>
          <span className="muted" style={{ whiteSpace: 'pre-line' }}>{n.body}</span>
        </button>
      ))}
    </Card>
  )
}

function DeliveryLog() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [filters, setFilters] = useState({ channel: null, status: null })
  const [testOpen, setTestOpen] = useState(false)
  const [to, setTo] = useState('')
  const list = useLoad(() => api.get('/notifications' + qs({ ...filters, take: 200 })), [filters.channel, filters.status])

  async function retry(n) { if (await run(() => api.post(`/notifications/${n.id}/retry`), 'Queued for retry')) list.reload(true) }
  async function sendTest() { if (await run(() => api.post('/notifications/test-email', { to }), 'Test email queued')) { setTestOpen(false); list.reload(true) } }

  return (
    <Card padded={false} title="Delivery log" actions={can('Notifications.Manage') && <Button size="sm" variant="secondary" onClick={() => setTestOpen(true)}>Send test email</Button>}>
      <div className="card-body" style={{ paddingBottom: 0 }}>
        <div className="toolbar">
          <Field label="Channel"><Select value={filters.channel} onChange={(v) => setFilters((f) => ({ ...f, channel: v }))} placeholder="All" numeric options={CHANNEL.map((label, value) => ({ value, label }))} /></Field>
          <Field label="Status"><Select value={filters.status} onChange={(v) => setFilters((f) => ({ ...f, status: v }))} placeholder="All" numeric options={STATUS.map((label, value) => ({ value, label }))} /></Field>
        </div>
      </div>
      <ErrorBox error={list.error} onRetry={list.reload} />
      {list.loading ? <Spinner /> : (
        <Table rows={list.data} empty="Nothing sent yet." columns={[
          { key: 'createdOn', label: 'When', render: (n) => dateTime(n.createdOn) },
          { key: 'channel', label: 'Channel', render: (n) => CHANNEL[n.channel] },
          { key: 'event', label: 'Event' },
          { key: 'to', label: 'To', render: (n) => n.to || <span className="muted">user #{n.userId}</span> },
          { key: 'subject', label: 'Subject' },
          { key: 'status', label: 'Status', render: (n) => <div><Badge tone={STATUS_TONE[n.status]}>{STATUS[n.status]}</Badge>{n.lastError && <div className="small" style={{ color: 'var(--danger)' }}>{n.lastError}</div>}</div> },
          { key: 'a', label: '', align: 'right', render: (n) => n.status === 3 && can('Notifications.Manage') && <Button size="sm" variant="secondary" onClick={() => retry(n)}>Retry</Button> },
        ]} />
      )}
      <Modal open={testOpen} title="Send a test email" onClose={() => setTestOpen(false)}
        footer={<><Button variant="ghost" onClick={() => setTestOpen(false)}>Cancel</Button><Button busy={busy} disabled={!to.includes('@')} onClick={sendTest}>Send</Button></>}>
        <Field label="Send to" hint="Checks the email settings in appsettings (SMTP or pickup folder)"><Input type="email" value={to} onChange={setTo} autoFocus /></Field>
      </Modal>
    </Card>
  )
}
