import { useState } from 'react'
import { api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, ErrorBox, Field, Input, Modal, PageHeader, Spinner, Table, useConfirm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { date } from '../lib/format'
import { useAction, useLoad } from '../lib/hooks'

export default function Users() {
  const { can, user: me } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [dialog, setDialog] = useState(null)   // { mode: 'new' | 'roles' | 'password', user }
  const users = useLoad(() => api.get('/users'))
  const roles = useLoad(() => (can('Roles.View') ? api.get('/roles') : Promise.resolve([])))
  const roleNames = (roles.data ?? []).filter((r) => r.isActive).map((r) => r.name)

  async function act(fn, msg) { if (await run(fn, msg)) { setDialog(null); users.reload(true) } }
  async function toggleActive(u) {
    if (u.isActive && !(await confirm(`Deactivate ${u.username}? They are signed out at once and can't log in.`, { confirmLabel: 'Deactivate', danger: true }))) return
    act(() => api.put(`/users/${u.id}/${u.isActive ? 'deactivate' : 'activate'}`), u.isActive ? 'User deactivated' : 'User activated')
  }

  return (
    <div className="stack">
      <PageHeader title="Users" subtitle="Staff and guest logins"
        actions={can('Users.Manage') && <Button onClick={() => setDialog({ mode: 'new' })}><Icon name="plus" />New user</Button>} />
      <Card padded={false}>
        <ErrorBox error={users.error} onRetry={users.reload} />
        {users.loading ? <Spinner /> : (
          <Table rows={users.data} columns={[
            { key: 'username', label: 'Username', render: (u) => <div><strong>{u.username}</strong>{u.username === me && <span className="muted small"> (you)</span>}<div className="muted small">{u.email}</div></div> },
            { key: 'roles', label: 'Roles', render: (u) => <div className="row">{u.roles.map((r) => <Badge key={r} tone={r === 'Admin' ? 'purple' : 'blue'}>{r}</Badge>)}</div> },
            { key: 'createdOn', label: 'Created', render: (u) => date(u.createdOn) },
            { key: 'state', label: 'Status', render: (u) => !u.isActive ? <Badge>Inactive</Badge> : u.isLockedOut ? <Badge tone="red">Locked out</Badge> : <Badge tone="green">Active</Badge> },
            {
              key: 'a', label: '', align: 'right', render: (u) => can('Users.Manage') && u.username !== me && (
                <div className="row" style={{ justifyContent: 'flex-end' }}>
                  {u.isLockedOut && <Button size="sm" variant="secondary" onClick={() => act(() => api.put(`/users/${u.id}/unlock`), 'Unlocked')}>Unlock</Button>}
                  <Button size="sm" variant="ghost" onClick={() => setDialog({ mode: 'roles', user: u })}>Roles</Button>
                  <Button size="sm" variant="ghost" onClick={() => setDialog({ mode: 'password', user: u })}>Reset password</Button>
                  <Button size="sm" variant="ghost" onClick={() => toggleActive(u)}>{u.isActive ? 'Deactivate' : 'Activate'}</Button>
                </div>
              ),
            },
          ]} />
        )}
      </Card>
      {dialog?.mode === 'new' && <NewUser roleNames={roleNames} busy={busy} onClose={() => setDialog(null)} onSave={(body) => act(() => api.post('/users', body), `User ${body.username} created`)} />}
      {dialog?.mode === 'roles' && <EditRoles user={dialog.user} roleNames={roleNames} busy={busy} onClose={() => setDialog(null)} onSave={(r) => act(() => api.put(`/users/${dialog.user.id}/roles`, { roles: r }), 'Roles updated')} />}
      {dialog?.mode === 'password' && <ResetPassword user={dialog.user} busy={busy} onClose={() => setDialog(null)} onSave={(p) => act(() => api.put(`/users/${dialog.user.id}/reset-password`, { newPassword: p }), 'Password reset')} />}
      {confirmDialog}
    </div>
  )
}

function RolePicker({ roleNames, value, onChange }) {
  return (
    <div className="row">
      {roleNames.map((r) => (
        <Checkbox key={r} label={r} checked={value.includes(r)} onChange={(c) => onChange(c ? [...value, r] : value.filter((x) => x !== r))} />
      ))}
    </div>
  )
}

function NewUser({ roleNames, busy, onClose, onSave }) {
  const [f, setF] = useState({ username: '', email: '', password: '', roles: [] })
  return (
    <Modal open title="New user" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={() => onSave(f)}>Create</Button></>}>
      <div className="form-grid">
        <Field label="Username"><Input value={f.username} onChange={(v) => setF({ ...f, username: v })} /></Field>
        <Field label="Email"><Input type="email" value={f.email} onChange={(v) => setF({ ...f, email: v })} /></Field>
        <Field label="Password" span={2} hint="8+ characters with upper and lower case, a digit and a symbol"><Input type="password" autoComplete="new-password" value={f.password} onChange={(v) => setF({ ...f, password: v })} /></Field>
        <Field label="Roles" span={2}><RolePicker roleNames={roleNames} value={f.roles} onChange={(r) => setF({ ...f, roles: r })} /></Field>
      </div>
    </Modal>
  )
}

function EditRoles({ user, roleNames, busy, onClose, onSave }) {
  const [r, setR] = useState(user.roles)
  return (
    <Modal open title={`Roles for ${user.username}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={() => onSave(r)}>Save</Button></>}>
      <RolePicker roleNames={roleNames} value={r} onChange={setR} />
    </Modal>
  )
}

function ResetPassword({ user, busy, onClose, onSave }) {
  const [p, setP] = useState('')
  return (
    <Modal open title={`Reset password for ${user.username}`} onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={p.length < 8} onClick={() => onSave(p)}>Reset</Button></>}>
      <Field label="New password" hint="They're signed out everywhere and use this from now on"><Input type="password" autoComplete="new-password" value={p} onChange={setP} autoFocus /></Field>
    </Modal>
  )
}
