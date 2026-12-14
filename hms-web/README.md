# HMS web (React front end)

React 19 + Vite front end for the HMS API. Plain JavaScript, React Router, no UI library.

## Run it

1. Start the API (Visual Studio, `dotnet run`, or `docker compose up -d`). By default the dev server expects it on `http://localhost:5055`.
2. In this folder:

   ```powershell
   npm install
   npm run dev
   ```

3. Open http://localhost:5173 and sign in with an HMS account.

In development, Vite forwards every `/api` call to the API, so no CORS setup is needed.
To point at another API address, copy `.env.example` to `.env.local` and set `HMS_API_URL`.

## Production build

```powershell
npm run build
```

This writes static files to `dist/`. Either:

- **Serve them from the same host as the API** (e.g. behind nginx/IIS with `/api` proxied to the API): leave `VITE_API_BASE` empty.
- **Serve them from a different host**: set `VITE_API_BASE` to the API's address before building, and list the site's
  origin in the API's `Cors:AllowedOrigins` setting (e.g. `Cors__AllowedOrigins__0=https://hms.example.com`).

React Router uses normal URLs, so the web server must send `index.html` for unknown paths (SPA fallback).

## What's where

| Path | Purpose |
|---|---|
| `src/api/client.js` | fetch wrapper: JWT, error messages, sign-out on 401, document viewer, CSV download |
| `src/api/enums.js` | labels for the numeric enums the API sends (order must match the C# enums) |
| `src/auth/AuthContext.jsx` | sign-in, session in `localStorage`, `can('Permission.Name')` |
| `src/components/` | layout (sidebar filtered by permission), UI kit, invoice viewer |
| `src/pages/` | one file per screen |

Menu items and buttons only show when the user's role has the matching permission. The API enforces the same
rules, so hiding is only for a cleaner screen, not for security.

Note: the restaurant endpoints send `type`/`status` as strings ("DineIn", "Pending"), while bookings and payments
send numbers. The pages handle both.
