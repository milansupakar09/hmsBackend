import { useState } from 'react'
import { useAuth } from '../auth/AuthContext'
import { Button, Field, Input } from '../components/ui'

export default function Login() {
  const { login } = useAuth()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState(null)
  const [busy, setBusy] = useState(false)

  async function submit(e) {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await login(username.trim(), password)
    } catch (err) {
      setError(err.message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="login-page">
      <div className="login-art">
        <div className="brand"><span className="brand-mark">H</span><span>HMS</span></div>
        <div>
          <h2>Run the front desk, restaurant and accounts from one place.</h2>
          <ul>
            <li>Bookings, check-in and check-out</li>
            <li>Restaurant orders and kitchen board</li>
            <li>GST invoices, credit and debit notes</li>
            <li>GSTR-1 / GSTR-3B summaries with ITC</li>
          </ul>
        </div>
        <small style={{ opacity: 0.7 }}>Hotel Management System</small>
      </div>
      <div className="login-panel">
        <form className="login-card card card-body" onSubmit={submit}>
          <div>
            <h1>Sign in</h1>
            <p className="muted">Use your HMS staff or guest account.</p>
          </div>
          {error && <div className="alert alert-error">{error}</div>}
          <Field label="Username">
            <Input value={username} onChange={setUsername} autoComplete="username" autoFocus required />
          </Field>
          <Field label="Password">
            <Input type="password" value={password} onChange={setPassword} autoComplete="current-password" required />
          </Field>
          <Button type="submit" size="lg" busy={busy}>Sign in</Button>
        </form>
      </div>
    </div>
  )
}
