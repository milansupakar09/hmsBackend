import { useEffect, useRef, useState } from 'react'
import { Button, Modal } from './ui'
import Icon from './Icon'

// Shows invoice / credit note / debit note HTML from the API, with Print.
// Opened by openHtml() in api/client.js through the 'hms:document' event.
export default function DocumentViewer() {
  const [doc, setDoc] = useState(null)
  const frame = useRef(null)

  useEffect(() => {
    const onDoc = (e) => setDoc(e.detail)
    window.addEventListener('hms:document', onDoc)
    return () => window.removeEventListener('hms:document', onDoc)
  }, [])

  function openInTab() {
    const url = URL.createObjectURL(new Blob([doc.html], { type: 'text/html' }))
    window.open(url, '_blank', 'noopener')
    setTimeout(() => URL.revokeObjectURL(url), 60000)
  }

  return (
    <Modal open={!!doc} wide title={doc?.title} onClose={() => setDoc(null)}
      footer={<>
        <Button variant="ghost" onClick={openInTab}>Open in new tab</Button>
        <Button variant="ghost" onClick={() => setDoc(null)}>Close</Button>
        <Button onClick={() => frame.current?.contentWindow?.print()}><Icon name="printer" size={16} />Print</Button>
      </>}>
      {/* sandbox: the document's own scripts can't run; same-origin so Print can reach it */}
      <iframe ref={frame} title={doc?.title} srcDoc={doc?.html} sandbox="allow-same-origin allow-modals"
        style={{ width: '100%', height: '70vh', border: '1px solid var(--border)', borderRadius: 8, background: '#fff' }} />
    </Modal>
  )
}
