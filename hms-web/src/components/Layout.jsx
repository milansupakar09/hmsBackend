import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { api } from '../api/client'
import { useAction, useLoad } from '../lib/hooks'
import Icon from './Icon'
import DocumentViewer from './DocumentViewer'
import { Button, Field, Input, Modal, useForm, useToast } from './ui'

// Sidebar: each link only shows when the user has one of its permissions.
// Guests (Customer role, no staff permissions) see only the 'guest' links.
export const NAV = [
  { section: null, items: [{ to: '/', label: 'Dashboard', icon: 'dashboard', end: true, staff: true }] },
  {
    section: 'My stay',
    items: [
      { to: '/my', label: 'My bookings', icon: 'home', end: true, guest: true },
      { to: '/my/room-service', label: 'Room service', icon: 'utensils', guest: true },
      { to: '/my/profile', label: 'My details', icon: 'user', guest: true },
    ],
  },
  {
    section: 'Front desk',
    items: [
      { to: '/bookings', label: 'Bookings', icon: 'calendar', perm: 'Bookings.View' },
      { to: '/customers', label: 'Customers', icon: 'users', perm: 'Customers.View' },
      { to: '/rooms', label: 'Rooms & venues', icon: 'bed', perm: 'Rooms.View' },
    ],
  },
  {
    section: 'Restaurant',
    items: [
      { to: '/restaurant', label: 'Orders (POS)', icon: 'utensils', perm: 'Restaurant.Orders' },
      { to: '/kitchen', label: 'Kitchen', icon: 'chef', perm: 'Restaurant.Kitchen' },
      { to: '/restaurant/setup', label: 'Menu & tables', icon: 'menu', perm: 'Restaurant.Menu' },
    ],
  },
  {
    section: 'Accounts',
    items: [
      { to: '/invoices', label: 'Invoices', icon: 'receipt', perm: 'Invoices.View' },
      { to: '/gst', label: 'GST returns', icon: 'landmark', perm: 'Reports.Gst' },
      { to: '/purchases', label: 'Purchases & ITC', icon: 'truck', perm: 'Purchases.View' },
    ],
  },
  {
    section: 'Administration',
    items: [
      { to: '/users', label: 'Users', icon: 'user', perm: 'Users.View' },
      { to: '/roles', label: 'Roles', icon: 'shield', perm: 'Roles.View' },
    ],
  },
]

export default function Layout() {
  const { user, roles, can, isGuest, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
  const [changingPassword, setChangingPassword] = useState(false)
  const visible = (i) => (i.guest ? isGuest : i.staff ? !isGuest : !i.perm || can(i.perm))
  const unread = useLoad(() => api.get('/notifications/my/unread-count'), [], { refreshMs: 30000 })

  return (
    <div className={`shell ${menuOpen ? 'menu-open' : ''}`}>
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-mark">H</span>
          <span>HMS</span>
        </div>
        <nav onClick={() => setMenuOpen(false)}>
          {NAV.map((group) => {
            const items = group.items.filter(visible)
            if (!items.length) return null
            return (
              <div key={group.section ?? 'main'} className="nav-group">
                {group.section && <div className="nav-section">{group.section}</div>}
                {items.map((i) => (
                  <NavLink key={i.to} to={i.to} end={i.end} className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                    <Icon name={i.icon} />
                    <span>{i.label}</span>
                  </NavLink>
                ))}
              </div>
            )
          })}
        </nav>
      </aside>

      <div className="main">
        <header className="topbar">
          <button className="icon-btn mobile-only" onClick={() => setMenuOpen((o) => !o)} aria-label="Menu"><Icon name="menu" /></button>
          <div className="topbar-spacer" />
          <button className="icon-btn bell" onClick={() => navigate('/notifications')} aria-label="Notifications" title="Notifications">
            <Icon name="bell" />
            {unread.data?.unread > 0 && <span className="bell-count">{unread.data.unread > 99 ? '99+' : unread.data.unread}</span>}
          </button>
          <div className="user-chip">
            <span className="avatar">{user?.[0]?.toUpperCase()}</span>
            <span className="user-meta">
              <strong>{user}</strong>
              <small>{roles.join(', ')}</small>
            </span>
          </div>
          <button className="icon-btn" onClick={() => setChangingPassword(true)} aria-label="Change password" title="Change password"><Icon name="key" /></button>
          <button className="icon-btn" onClick={logout} aria-label="Sign out" title="Sign out"><Icon name="logout" /></button>
        </header>
        <main className="content">
          <Outlet context={{ refreshUnread: () => unread.reload(true) }} />
          <DocumentViewer />
        </main>
      </div>
      {changingPassword && <ChangePasswordDialog onClose={() => setChangingPassword(false)} onDone={logout} />}
    </div>
  )
}

// POST api/auth/change-password. The API ends the current session afterwards, so sign out and log in again.
function ChangePasswordDialog({ onClose, onDone }) {
  const toast = useToast()
  const [run, busy] = useAction(toast)
  const [f, set] = useForm({ currentPassword: '', newPassword: '', confirm: '' })
  const mismatch = f.confirm && f.newPassword !== f.confirm
  async function save() {
    const ok = await run(() => api.post('/auth/change-password', { currentPassword: f.currentPassword, newPassword: f.newPassword }), 'Password changed. Please sign in with your new password.')
    if (ok) onDone()
  }
  return (
    <Modal open title="Change password" onClose={onClose}
      footer={<><Button variant="ghost" onClick={onClose}>Cancel</Button><Button busy={busy} disabled={!f.currentPassword || !f.newPassword || f.newPassword !== f.confirm} onClick={save}>Change password</Button></>}>
      <div className="form-grid">
        <Field label="Current password" span={2}><Input type="password" value={f.currentPassword} onChange={(v) => set('currentPassword', v)} autoFocus autoComplete="current-password" /></Field>
        <Field label="New password" hint="8+ chars, upper, lower, digit, symbol"><Input type="password" value={f.newPassword} onChange={(v) => set('newPassword', v)} autoComplete="new-password" /></Field>
        <Field label="Repeat new password" hint={mismatch ? "Doesn't match" : undefined}><Input type="password" value={f.confirm} onChange={(v) => set('confirm', v)} autoComplete="new-password" /></Field>
      </div>
      <p className="muted small">You'll be signed out afterwards and can sign in with the new password.</p>
    </Modal>
  )
}
