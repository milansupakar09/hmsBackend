import { useState } from 'react'
import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext'
import { api } from '../api/client'
import { useLoad } from '../lib/hooks'
import Icon from './Icon'
import DocumentViewer from './DocumentViewer'

// Sidebar: each link only shows when the user has one of its permissions
export const NAV = [
  { section: null, items: [{ to: '/', label: 'Dashboard', icon: 'dashboard', end: true }] },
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
  const { user, roles, can, logout } = useAuth()
  const navigate = useNavigate()
  const [menuOpen, setMenuOpen] = useState(false)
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
            const items = group.items.filter((i) => !i.perm || can(i.perm))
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
          <button className="icon-btn" onClick={logout} aria-label="Sign out" title="Sign out"><Icon name="logout" /></button>
        </header>
        <main className="content">
          <Outlet context={{ refreshUnread: () => unread.reload(true) }} />
          <DocumentViewer />
        </main>
      </div>
    </div>
  )
}
