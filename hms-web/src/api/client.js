// Thin fetch wrapper for the HMS API.
// - adds the JWT, sends/parses JSON
// - turns API errors ({ message } or validation problem details) into readable Error messages
// - tells the app when the token is rejected (401) so it can sign out

const BASE = (import.meta.env.VITE_API_BASE || '') + '/api'
const SESSION_KEY = 'hms.session'

export function getToken() {
  try { return JSON.parse(localStorage.getItem(SESSION_KEY) || 'null')?.token ?? null } catch { return null }
}

async function errorMessage(res) {
  let data = null
  try { data = await res.json() } catch { /* not JSON */ }
  if (data?.message) return data.message
  if (data?.errors) return Object.entries(data.errors).map(([k, v]) => `${k}: ${[].concat(v).join(' ')}`).join(' · ')
  if (data?.title) return data.title
  if (res.status === 401) return 'Your session has ended. Please sign in again.'
  if (res.status === 403) return "You don't have permission to do that."
  if (res.status === 404) return 'Not found.'
  if (res.status === 429) return 'Too many requests. Please wait a moment.'
  return `Request failed (${res.status}).`
}

export async function request(path, { method = 'GET', body, auth = true, raw = false } = {}) {
  const headers = {}
  const isForm = body instanceof FormData   // file uploads: the browser sets the multipart boundary itself
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  const token = auth ? getToken() : null
  if (token) headers.Authorization = `Bearer ${token}`

  const res = await fetch(BASE + path, { method, headers, body: body === undefined ? undefined : isForm ? body : JSON.stringify(body) })

  if (res.status === 401 && auth) window.dispatchEvent(new Event('hms:unauthorized'))
  if (!res.ok) {
    const err = new Error(await errorMessage(res))
    err.status = res.status
    throw err
  }
  if (raw) return res
  if (res.status === 204) return null
  const type = res.headers.get('content-type') || ''
  return type.includes('json') ? res.json() : res.text()
}

export const api = {
  get: (path) => request(path),
  post: (path, body = {}) => request(path, { method: 'POST', body }),
  put: (path, body = {}) => request(path, { method: 'PUT', body }),
  del: (path) => request(path, { method: 'DELETE' }),
  upload: (path, formData) => request(path, { method: 'POST', body: formData }),
}

// Images behind the API's login (room photos): fetch with the token, return an object URL for <img src>.
// Revoke it with URL.revokeObjectURL when the image is no longer shown.
export async function blobUrl(path) {
  const res = await request(path, { raw: true })
  return URL.createObjectURL(await res.blob())
}

// Build a query string, skipping empty values: qs({ status: 0, from: '' }) -> "?status=0"
export function qs(params) {
  const entries = Object.entries(params).filter(([, v]) => v !== undefined && v !== null && v !== '')
  return entries.length ? '?' + new URLSearchParams(entries).toString() : ''
}

// Invoices, credit notes...: the API needs the token, so fetch the HTML and show it in the
// in-app document viewer (DocumentViewer in Layout), which can print it. No popups involved.
export async function openHtml(path, title = 'Document') {
  const html = await request(path)
  window.dispatchEvent(new CustomEvent('hms:document', { detail: { html, title } }))
}

// CSV downloads (GSTR-1 sections)
export async function download(path, fallbackName = 'download.csv') {
  const res = await request(path, { raw: true })
  const disposition = res.headers.get('content-disposition') || ''
  const name = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition)?.[1] || fallbackName
  const url = URL.createObjectURL(await res.blob())
  const a = Object.assign(document.createElement('a'), { href: url, download: decodeURIComponent(name) })
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 5000)
}

export { SESSION_KEY }
