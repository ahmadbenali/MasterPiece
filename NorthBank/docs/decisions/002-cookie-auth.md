
Status: accepted (2026-11)

## Problem
Razor pages are opened by the browser, which never sends localStorage.

## Decision
ASP.NET cookie authentication: HttpOnly, HTTPS only, 30 minutes sliding.

## Rejected
- JWT in localStorage: not sent on page loads, and scripts can read it.
- JWT in a cookie: works, but adds a signing key for no benefit here.

## Result
Simple and safe. A future mobile app or separate API would need JWT.


