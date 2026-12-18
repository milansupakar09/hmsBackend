// Menu CSV import: parse the file and check each row the same way the API does (MenuItemRequestDto),
// so problems are shown per row before anything is sent.

// Columns, in template order. Headers are matched case-insensitively, ignoring spaces, _ and -,
// and a few common alternatives are accepted (e.g. "Veg", "Price before GST").
export const MENU_COLUMNS = [
  { key: 'name', header: 'Name', aliases: ['item', 'itemname', 'dish'] },
  { key: 'category', header: 'Category', aliases: ['section', 'type'] },
  { key: 'price', header: 'Price', aliases: ['pricebeforegst', 'rate', 'amount'] },
  { key: 'description', header: 'Description', aliases: ['details'] },
  { key: 'isVeg', header: 'Veg', aliases: ['isveg', 'vegetarian', 'vegnonveg'] },
  { key: 'isAvailable', header: 'Available', aliases: ['isavailable', 'instock'] },
  { key: 'displayOrder', header: 'Display order', aliases: ['displayorder', 'order', 'sortorder', 'sequence'] },
]

export const MENU_TEMPLATE =
  'Name,Category,Price,Description,Veg,Available,Display order\r\n' +
  'Paneer Tikka,Starters,280,Cottage cheese grilled in a tandoor,yes,yes,1\r\n' +
  'Chicken Biryani,Main Course,350,"Dum biryani, served with raita",no,yes,1\r\n' +
  'Masala Chai,Beverages,60,,yes,yes,1\r\n'

// RFC 4180-style CSV: quoted fields, "" inside quotes, commas/newlines inside quotes, CRLF or LF, BOM.
export function parseCsv(text) {
  const rows = []
  let row = [], field = '', quoted = false
  const s = text.replace(/^\uFEFF/, '')
  for (let i = 0; i < s.length; i++) {
    const c = s[i]
    if (quoted) {
      if (c === '"') {
        if (s[i + 1] === '"') { field += '"'; i++ } else quoted = false
      } else field += c
    } else if (c === '"' && field === '') quoted = true
    else if (c === ',') { row.push(field); field = '' }
    else if (c === '\n' || c === '\r') {
      if (c === '\r' && s[i + 1] === '\n') i++
      row.push(field); rows.push(row); row = []; field = ''
    } else field += c
  }
  if (field !== '' || row.length) { row.push(field); rows.push(row) }
  return rows
}

const norm = (h) => h.toLowerCase().replace(/[\s_-]+/g, '')

function parseBool(value, fallback) {
  const v = norm(value)
  if (v === '') return { value: fallback }
  if (['yes', 'y', 'true', '1', 'veg', 'v'].includes(v)) return { value: true }
  if (['no', 'n', 'false', '0', 'nonveg', 'nv'].includes(v)) return { value: false }
  return { error: `"${value}" isn't yes/no` }
}

// Returns { items, errors } where items have the API's field names plus `row` (line in the file) and
// `problems` (messages for that row); errors are file-level problems (missing columns, empty file).
export function readMenuCsv(text) {
  const rows = parseCsv(text).filter((r) => r.some((c) => c.trim() !== ''))
  if (rows.length < 2) return { items: [], errors: ['The file has no rows under the header line.'] }

  const header = rows[0].map(norm)
  const index = {}
  for (const col of MENU_COLUMNS) {
    const at = header.findIndex((h) => h === norm(col.header) || col.aliases.includes(h))
    if (at >= 0) index[col.key] = at
  }
  const missing = ['name', 'category', 'price'].filter((k) => index[k] === undefined)
  if (missing.length) {
    const names = missing.map((k) => MENU_COLUMNS.find((c) => c.key === k).header)
    return { items: [], errors: [`Missing column${names.length > 1 ? 's' : ''}: ${names.join(', ')}. The first line must be the header (download the template to see it).`] }
  }

  // Line numbers count the header as line 1; blank lines were dropped, so track the original positions
  const lineOf = []
  parseCsv(text).forEach((r, i) => { if (r.some((c) => c.trim() !== '')) lineOf.push(i + 1) })

  const seen = new Map()
  const items = rows.slice(1).map((r, i) => {
    const cell = (k) => (index[k] === undefined ? '' : (r[index[k]] ?? '').trim())
    const problems = []
    const row = lineOf[i + 1]

    const name = cell('name')
    if (name.length < 2 || name.length > 100) problems.push('Name must be 2–100 characters')
    const key = name.toLowerCase()
    if (name && seen.has(key)) problems.push(`Same name as line ${seen.get(key)}`)
    else if (name) seen.set(key, row)

    const category = cell('category')
    if (category.length < 2 || category.length > 50) problems.push('Category must be 2–50 characters')

    const priceText = cell('price').replace(/[₹,\s]/g, '').replace(/^rs\.?/i, '')
    const price = Number(priceText)
    if (priceText === '' || !Number.isFinite(price) || price < 0.01 || price > 1000000) problems.push('Price must be a number from 0.01 to 10,00,000')

    const description = cell('description')
    if (description.length > 300) problems.push('Description is over 300 characters')

    const veg = parseBool(cell('isVeg'), false)
    if (veg.error) problems.push(`Veg: ${veg.error}`)
    const available = parseBool(cell('isAvailable'), true)
    if (available.error) problems.push(`Available: ${available.error}`)

    const orderText = cell('displayOrder')
    const displayOrder = orderText === '' ? 0 : Number(orderText)
    if (!Number.isInteger(displayOrder) || displayOrder < 0 || displayOrder > 10000) problems.push('Display order must be a whole number from 0 to 10000')

    return {
      row, name, category, price: Math.round(price * 100) / 100, description: description || null,
      isVeg: veg.value ?? false, isAvailable: available.value ?? true, displayOrder: Number.isInteger(displayOrder) ? displayOrder : 0,
      problems,
    }
  })
  const errors = items.length > 1000 ? ['A file can have at most 1000 items; split it into smaller files.'] : []
  return { items, errors }
}
