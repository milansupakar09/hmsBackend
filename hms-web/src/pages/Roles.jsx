import { useMemo, useState } from 'react'
import { api } from '../api/client'
import { useAuth } from '../auth/AuthContext'
import { Badge, Button, Card, Checkbox, ErrorBox, Field, Input, Modal, PageHeader, Spinner, Table, useConfirm, useToast } from '../components/ui'
import Icon from '../components/Icon'
import { useAction, useLoad } from '../lib/hooks'

export default function Roles() {
  const { can } = useAuth()
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [confirm, confirmDialog] = useConfirm()
  const [editing, setEditing] = useState(null)
  const roles = useLoad(() => api.get('/roles'))
  const perms = useLoad(() => api.get('/roles/permissions'))

  async function remove(r) {
    if (!(await confirm(`Delete the ${r.name} role?`, { confirmLabel: 'Delete', danger: true }))) return
    if (await run(() => api.del(`/roles/${r.id}`), 'Role deleted')) roles.reload(true)
  }
  async function save(f) {
    let ok
    if (editing.id) {
      ok = await run(() => api.put(`/roles/${editing.id}`, { name: f.name, description: f.description || null, isActive: f.isActive }))
      ok = ok && await run(() => api.put(`/roles/${editing.id}/permissions`, { permissions: f.permissions }), 'Role saved')
    } else {
      ok = await run(() => api.post('/roles', { name: f.name, description: f.description || null, permissions: f.permissions }), 'Role created')
    }
    if (ok) { setEditing(null); roles.reload(true) }
  }

  return (
    <div className="stack">
      <PageHeader title="Roles" subtitle="What each role is allowed to do. Changes apply at once, without signing in again."
        actions={can('Roles.Manage') && <Button onClick={() => setEditing({})}><Icon name="plus" />New role</Button>} />
      <Card padded={false}>
        <ErrorBox error={roles.error} onRetry={roles.reload} />
        {roles.loading ? <Spinner /> : (
          <Table rows={roles.data} columns={[
            { key: 'name', label: 'Role', render: (r) => <div><strong>{r.name}</strong> {r.isSystem && <Badge tone="purple">System</Badge>}<div className="muted small">{r.description}</div></div> },
            { key: 'permissions', label: 'Permissions', render: (r) => r.name === 'Admin' ? <span className="muted">Everything</span> : `${r.permissions.length}` },
            { key: 'userCount', label: 'Users' },
            { key: 'isActive', label: 'Status', render: (r) => r.isActive ? <Badge tone="green">Active</Badge> : <Badge>Inactive</Badge> },
            {
              key: 'a', label: '', align: 'right', render: (r) => can('Roles.Manage') && r.name !== 'Admin' && (
                <div className="row" style={{ justifyContent: 'flex-end' }}>
                  <Button size="sm" variant="ghost" onClick={() => setEditing(r)}>Edit</Button>
                  {!r.isSystem && <Button size="sm" variant="ghost" onClick={() => remove(r)}>Delete</Button>}
                </div>
              ),
            },
          ]} />
        )}
      </Card>
      {editing && <RoleDialog role={editing} allPermissions={perms.data ?? []} busy={busy} onClose={() => setEditing(null)} onSave={save} />}
      {confirmDialog}
    </div>
  )
}

function RoleDialog({ role, allPermissions, busy, onClose, onSave }) {
  const [f, setF] = useState({ name: role.name ?? '', description: role.description ?? '', isActive: role.isActive ?? true, permissions: role.permissions ?? [] })
  const groups = useMemo(() => {
    const g = {}
    for (const p of allPermissions) (g[p.group] ??= []).push(p)
    return Object.entries(g)
  }, [allPermissions])
  const has = (n) => f.permissions.includes(n)
  const toggle = (n, on) => setF((x) => ({ ...x, permissions: on ? [...x.permissions, n] : x.permissions.filter((p) => p !== n) }))
  const toggleGroup = (list, on) => setF((x) => ({ ...x, permissions: on ? [...new Set([...x.permissions, ...list.map((p) => p.name)])] : x.permissions.filter((p) => !list.some((l) => l.name === p)) }))

  return (
    <Modal open wide title={role.id ? `Edit role: ${role.name}` : 'New role'} onClose={onClose}
      footer={<><span className="muted" style={{ marginRight: 'auto' }}>{f.permissions.length} permission(s)</span><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} onClick={() => onSave(f)}>Save</Button></>}>
      <div className="form-grid" style={{ marginBottom: 16 }}>
        <Field label="Name"><Input value={f.name} onChange={(v) => setF({ ...f, name: v })} disabled={role.isSystem} /></Field>
        <Field label="Description"><Input value={f.description} onChange={(v) => setF({ ...f, description: v })} /></Field>
        {role.id && <div className="span-2"><Checkbox checked={f.isActive} onChange={(v) => setF({ ...f, isActive: v })} label="Active (users with only inactive roles lose access)" /></div>}
      </div>
      <div className="perm-groups">
        {groups.map(([group, list]) => (
          <div key={group} className="perm-group card card-body">
            <h4 className="row between">{group}
              <Button size="sm" variant="ghost" onClick={() => toggleGroup(list, !list.every((p) => has(p.name)))}>{list.every((p) => has(p.name)) ? 'None' : 'All'}</Button>
            </h4>
            {list.map((p) => <span key={p.name} title={p.description}><Checkbox label={p.name.split('.').slice(1).join('.')} checked={has(p.name)} onChange={(on) => toggle(p.name, on)} /></span>)}
          </div>
        ))}
      </div>
    </Modal>
  )
}
