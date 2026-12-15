import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import { request, SESSION_KEY } from '../api/client'
import { ROLE_ADMIN, ROLE_CUSTOMER } from '../api/enums'

const AuthContext = createContext(null)

function loadSession() {
  try {
    const s = JSON.parse(localStorage.getItem(SESSION_KEY) || 'null')
    return s && new Date(s.expiresAt) > new Date() ? s : null
  } catch {
    return null
  }
}

export function AuthProvider({ children }) {
  const [session, setSession] = useState(loadSession)

  const logout = useCallback(() => {
    localStorage.removeItem(SESSION_KEY)
    setSession(null)
  }, [])

  const login = useCallback(async (username, password) => {
    const res = await request('/auth/login', { method: 'POST', body: { username, password }, auth: false })
    const s = { token: res.token, expiresAt: res.expiresAt, username: res.username, roles: res.roles, permissions: res.permissions }
    localStorage.setItem(SESSION_KEY, JSON.stringify(s))
    setSession(s)
  }, [])

  // Sign out when the API rejects the token, or when it expires
  useEffect(() => {
    const onUnauthorized = () => logout()
    window.addEventListener('hms:unauthorized', onUnauthorized)
    let timer
    if (session) timer = setTimeout(logout, Math.max(0, new Date(session.expiresAt) - new Date()))
    return () => { window.removeEventListener('hms:unauthorized', onUnauthorized); clearTimeout(timer) }
  }, [session, logout])

  const value = useMemo(() => {
    const isAdmin = !!session?.roles?.includes(ROLE_ADMIN)
    // can('Rooms.Create') / can(['A', 'B']) = any of them
    const can = (perm) => !!session && (isAdmin || [].concat(perm).some((p) => session.permissions?.includes(p)))
    // A guest login (Customer role) with no staff permissions gets the guest pages instead of the staff ones
    const isGuest = !!session?.roles?.includes(ROLE_CUSTOMER) && !isAdmin && !(session.permissions?.length)
    return { session, user: session?.username, roles: session?.roles ?? [], isAdmin, isGuest, can, login, logout }
  }, [session, login, logout])

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export const useAuth = () => useContext(AuthContext)
