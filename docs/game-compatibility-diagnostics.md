# Game compatibility diagnostics

Xiletrade supports two separate trade API families. The automated checks in
`Xiletrade.Test/CI/Live` are intended to prevent a change for one game from
silently redirecting requests for the other.

## Automated checks

- `TradeLinkTests`: accepts PoE 1 and PoE 2 trade URL formats, rejects malformed
  URLs and rejects the PoE 1 path shape on the PoE 2 trade host.
- `TradeLinkTests`: checks decoding of gzip/base64url PoE 2 search IDs and safe
  rejection of invalid or legacy IDs.
- `TradeLinkTests`: checks that seller search JSON preserves and escapes the
  account filter.
- `GameCompatibilityTests`: checks PoE 1 vs PoE 2 search, fetch, exchange,
  whisper, live websocket, search-page, update-data, poe.ninja and currency
  exchange routes, including the Brazilian gateway.
- The personal GitHub Actions workflow runs the test project before publishing
  the Windows application.

These tests are offline: they validate routing and parsing without sending
requests or consuming trade API rate limits. They do not claim that the live
servers, account session, or current league are reachable.

## Manual smoke test before publishing

Run these checks once with PoE 1 selected and again with PoE 2 selected:

1. Run a normal item search and open at least one result page.
2. Fetch a result page and verify item details and prices render.
3. Run a currency/exchange search.
4. Start one Live Search from a saved preset.
5. Paste a copied trade URL from the matching game's trade site and start it.
6. Open a seller's listings from a result; verify the seller filter, listing page,
   prices and browser link.
7. Verify that a link belonging to the other game is rejected with a clear
   message rather than sent to the currently selected game's API.
8. Confirm that live-search session and fetch limits still apply.

Do not use a link from one game while the other game is selected. Do not run
large batches of requests just to test compatibility.
