import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/AuthContext'
import Layout from './components/Layout'
import { Empty } from './components/ui'
import Login from './pages/Login'
import Dashboard from './pages/Dashboard'
import Bookings from './pages/Bookings'
import BookingDetail from './pages/BookingDetail'
import Customers from './pages/Customers'
import Rooms from './pages/Rooms'
import RestaurantPos from './pages/RestaurantPos'
import Kitchen from './pages/Kitchen'
import RestaurantSetup from './pages/RestaurantSetup'
import Invoices from './pages/Invoices'
import GstReturns from './pages/GstReturns'
import Purchases from './pages/Purchases'
import Notifications from './pages/Notifications'
import Users from './pages/Users'
import Roles from './pages/Roles'
import { MyBooking, MyBookings, MyProfile, RoomService } from './pages/Guest'

// Route guard: hide pages the user has no permission for (the API enforces it anyway)
function Allow({ perm, children }) {
  const { can } = useAuth()
  return can(perm) ? children : <Empty>You don't have access to this page.</Empty>
}

// Guest pages: only for guest logins (Customer role); the API's "my" endpoints refuse anyone else
function GuestOnly({ children }) {
  const { isGuest } = useAuth()
  return isGuest ? children : <Empty>This page is for hotel guests.</Empty>
}

export default function App() {
  const { session, isGuest } = useAuth()
  if (!session) return <Login />

  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={isGuest ? <Navigate to="/my" replace /> : <Dashboard />} />
        <Route path="my" element={<GuestOnly><MyBookings /></GuestOnly>} />
        <Route path="my/bookings/:id" element={<GuestOnly><MyBooking /></GuestOnly>} />
        <Route path="my/room-service" element={<GuestOnly><RoomService /></GuestOnly>} />
        <Route path="my/profile" element={<GuestOnly><MyProfile /></GuestOnly>} />
        <Route path="bookings" element={<Allow perm="Bookings.View"><Bookings /></Allow>} />
        <Route path="bookings/:id" element={<Allow perm="Bookings.View"><BookingDetail /></Allow>} />
        <Route path="customers" element={<Allow perm="Customers.View"><Customers /></Allow>} />
        <Route path="rooms" element={<Allow perm="Rooms.View"><Rooms /></Allow>} />
        <Route path="restaurant" element={<Allow perm="Restaurant.Orders"><RestaurantPos /></Allow>} />
        <Route path="restaurant/setup" element={<Allow perm="Restaurant.Menu"><RestaurantSetup /></Allow>} />
        <Route path="kitchen" element={<Allow perm="Restaurant.Kitchen"><Kitchen /></Allow>} />
        <Route path="invoices" element={<Allow perm="Invoices.View"><Invoices /></Allow>} />
        <Route path="gst" element={<Allow perm="Reports.Gst"><GstReturns /></Allow>} />
        <Route path="purchases" element={<Allow perm="Purchases.View"><Purchases /></Allow>} />
        <Route path="notifications" element={<Notifications />} />
        <Route path="users" element={<Allow perm="Users.View"><Users /></Allow>} />
        <Route path="roles" element={<Allow perm="Roles.View"><Roles /></Allow>} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  )
}
