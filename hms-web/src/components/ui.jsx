import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'

// ---------------------------------------------------------------- basics

export function Button({ variant = 'primary', size, busy, children, className = '', ...props }) {
  return (
    <button className={`btn btn-${variant} ${size ? 'btn-' + size : ''} ${className}`} disabled={busy || props.disabled} {...props}>
      {busy ? <span className="spinner spinner-sm" /> : null}
      {children}
    </button>
  )
}

export function Card({ title, actions, children, className = '', padded = true }) {
  return (
    <section className={`card ${className}`}>
      {(title || actions) && (
        <header className="card-header">
          {title && <h3>{title}</h3>}
          {actions && <div className="card-actions">{actions}</div>}
        </header>
      )}
      <div className={padded ? 'card-body' : ''}>{children}</div>
    </section>
  )
}

export function PageHeader({ title, subtitle, actions }) {
  return (
    <div className="page-header">
      <div>
        <h1>{title}</h1>
        {subtitle && <p className="muted">{subtitle}</p>}
      </div>
      {actions && <div className="page-actions">{actions}</div>}
    </div>
  )
}

export function Badge({ tone = 'gray', children }) {
  return <span className={`badge badge-${tone}`}>{children}</span>
}

export function Spinner({ label }) {
  return <div className="loading"><span className="spinner" />{label && <span>{label}</span>}</div>
}

export function Empty({ children = 'Nothing here yet.' }) {
  return <div className="empty">{children}</div>
}

export function ErrorBox({ error, onRetry }) {
  if (!error) return null
  return (
    <div className="alert alert-error">
      <span>{error}</span>
      {onRetry && <Button variant="ghost" size="sm" onClick={() => onRetry()}>Retry</Button>}
    </div>
  )
}

export function Stat({ label, value, hint, tone }) {
  return (
    <div className={`stat ${tone ? 'stat-' + tone : ''}`}>
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {hint && <div className="stat-hint">{hint}</div>}
    </div>
  )
}

export function Tabs({ tabs, value, onChange }) {
  return (
    <div className="tabs" role="tablist">
      {tabs.map((t) => (
        <button key={t.value} role="tab" aria-selected={value === t.value} className={value === t.value ? 'active' : ''} onClick={() => onChange(t.value)}>
          {t.label}
        </button>
      ))}
    </div>
  )
}

// ---------------------------------------------------------------- table

// columns: [{ key, label, render?: (row) => node, align?: 'right' }]
export function Table({ columns, rows, rowKey = 'id', onRowClick, empty = 'No records.' }) {
  if (!rows?.length) return <Empty>{empty}</Empty>
  return (
    <div className="table-wrap">
      <table className="table">
        <thead>
          <tr>{columns.map((c) => <th key={c.key} style={{ textAlign: c.align }}>{c.label}</th>)}</tr>
        </thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={r[rowKey] ?? i} onClick={onRowClick ? () => onRowClick(r) : undefined} className={onRowClick ? 'clickable' : ''}>
              {columns.map((c) => <td key={c.key} style={{ textAlign: c.align }}>{c.render ? c.render(r) : r[c.key]}</td>)}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}

// ---------------------------------------------------------------- modal

export function Modal({ title, open, onClose, children, footer, wide }) {
  useEffect(() => {
    if (!open) return
    const onKey = (e) => e.key === 'Escape' && onClose?.()
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [open, onClose])
  if (!open) return null
  return (
    <div className="modal-backdrop" onMouseDown={(e) => e.target === e.currentTarget && onClose?.()}>
      <div className={`modal ${wide ? 'modal-wide' : ''}`} role="dialog" aria-modal="true" aria-label={title}>
        <header className="modal-header">
          <h3>{title}</h3>
          <button className="icon-btn" onClick={onClose} aria-label="Close">×</button>
        </header>
        <div className="modal-body">{children}</div>
        {footer && <footer className="modal-footer">{footer}</footer>}
      </div>
    </div>
  )
}

// ---------------------------------------------------------------- forms

export function Field({ label, hint, children, span }) {
  return (
    <label className={`field ${span ? 'span-' + span : ''}`}>
      <span className="field-label">{label}</span>
      {children}
      {hint && <span className="field-hint">{hint}</span>}
    </label>
  )
}

export function Input({ value, onChange, ...props }) {
  return <input className="input" value={value ?? ''} onChange={(e) => onChange?.(e.target.value)} {...props} />
}

export function NumberInput({ value, onChange, ...props }) {
  return (
    <input
      className="input"
      type="number"
      value={value ?? ''}
      onChange={(e) => onChange?.(e.target.value === '' ? null : Number(e.target.value))}
      {...props}
    />
  )
}

export function Select({ value, onChange, options, placeholder, numeric, ...props }) {
  return (
    <select
      className="input"
      value={value ?? ''}
      onChange={(e) => {
        const v = e.target.value
        onChange?.(v === '' ? null : numeric ? Number(v) : v)
      }}
      {...props}
    >
      {placeholder !== undefined && <option value="">{placeholder}</option>}
      {options.map((o) => <option key={o.value} value={o.value}>{o.label}</option>)}
    </select>
  )
}

export function Checkbox({ checked, onChange, label }) {
  return (
    <label className="checkbox">
      <input type="checkbox" checked={!!checked} onChange={(e) => onChange?.(e.target.checked)} />
      <span>{label}</span>
    </label>
  )
}

// Simple form state: const [form, set, setForm] = useForm({ name: '' }); set('name', 'x')
export function useForm(initial) {
  const [form, setForm] = useState(initial)
  const set = useCallback((key, value) => setForm((f) => ({ ...f, [key]: value })), [])
  return [form, set, setForm]
}

// ---------------------------------------------------------------- toasts

const ToastContext = createContext(null)

export function ToastProvider({ children }) {
  const [toasts, setToasts] = useState([])
  const push = useCallback((tone, text) => {
    const id = Math.random().toString(36).slice(2)
    setToasts((t) => [...t, { id, tone, text }])
    setTimeout(() => setToasts((t) => t.filter((x) => x.id !== id)), tone === 'error' ? 7000 : 3500)
  }, [])
  const api = useMemo(() => ({ success: (t) => push('success', t), error: (t) => push('error', t), info: (t) => push('info', t) }), [push])
  return (
    <ToastContext.Provider value={api}>
      {children}
      <div className="toasts" aria-live="polite">
        {toasts.map((t) => <div key={t.id} className={`toast toast-${t.tone}`}>{t.text}</div>)}
      </div>
    </ToastContext.Provider>
  )
}

export const useToast = () => useContext(ToastContext)

// Confirm dialog without window.confirm styling issues
export function useConfirm() {
  const [state, setState] = useState(null)
  const confirm = useCallback((message, { confirmLabel = 'Confirm', danger } = {}) =>
    new Promise((resolve) => setState({ message, confirmLabel, danger, resolve })), [])
  const close = (result) => { state?.resolve(result); setState(null) }
  const dialog = (
    <Modal
      open={!!state}
      title="Please confirm"
      onClose={() => close(false)}
      footer={<>
        <Button variant="ghost" onClick={() => close(false)}>Cancel</Button>
        <Button variant={state?.danger ? 'danger' : 'primary'} onClick={() => close(true)}>{state?.confirmLabel}</Button>
      </>}
    >
      <p>{state?.message}</p>
    </Modal>
  )
  return [confirm, dialog]
}
