import { useCallback, useEffect, useRef, useState } from 'react'

// Load data on mount (and when deps change): const { data, loading, error, reload } = useLoad(() => api.get('/x'), [id])
export function useLoad(fn, deps = [], { refreshMs } = {}) {
  const [state, setState] = useState({ data: null, loading: true, error: null })
  const fnRef = useRef(fn)
  fnRef.current = fn

  const reload = useCallback(async (quiet = false) => {
    if (!quiet) setState((s) => ({ ...s, loading: true, error: null }))
    try {
      const data = await fnRef.current()
      setState({ data, loading: false, error: null })
      return data
    } catch (e) {
      setState((s) => ({ ...s, loading: false, error: e.message }))
    }
  }, [])

  useEffect(() => {
    reload()
    if (!refreshMs) return
    const t = setInterval(() => reload(true), refreshMs)
    return () => clearInterval(t)
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps)

  return { ...state, reload, setData: (data) => setState((s) => ({ ...s, data })) }
}

// Run an action with a busy flag; errors go to the toast passed in
export function useAction(toast) {
  const [busy, setBusy] = useState(false)
  const run = useCallback(async (fn, success) => {
    setBusy(true)
    try {
      const result = await fn()
      if (success) toast?.success(typeof success === 'function' ? success(result) : success)
      return result ?? true
    } catch (e) {
      toast?.error(e.message)
      return null
    } finally {
      setBusy(false)
    }
  }, [toast])
  return [run, busy]
}
