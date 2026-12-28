Status: accepted (2026-12-22)

## Problem
The ATM page showed two invented rows and a drawn map.

## Decision
- One table, `Atms`, for machines and branches (`IsBranch`), with one set of opening hours. A branch's hours also count for its ATM.
- The server decides "Open now" in Jordan time (UTC+3 all year).
- The 8 locations are demo data in the migration: real places, but no real machines.
- The map is an OpenStreetMap page inside ours (an iframe). It needs no key and no library.
- "Nearest to me" is calculated in the browser. The exact location is never sent to our server. OpenStreetMap sees the customer's IP address and which place is on the map.

## Rejected
- `OpeningHours` with one row per day, and `Branches`: more tables than 8 places need.
- Google Maps: needs a key and a billing account.

## Known limits
- Since 2026-12-28 a manager edits the locations on `/manager/atms`. The 8 seeded rows are still in `AtmConfiguration`: changing them there makes a migration that overwrites a manager's edit. Only places in Jordan are accepted, because the hours use Jordan time.
- Public holidays are not known.
- Without internet the map is empty; the list still works.
