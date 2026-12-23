Status: accepted (2026-12-05). Replaces the old rule "SQL script is the source of truth, no migrations".

## Problem
The old rule kept the schema in `Database/NorthBank.sql` and the C# classes only matched it. Schema changes meant hand-written SQL, and the live database had drifted from the script (for example `UX_Accounts_OneCustomer`, decision 003, existed only in the database).

## Decision
Code first. The C# classes plus `Data/Configurations` define the schema, and EF migrations change the database. Migrations: `InitialCreate` (6 tables), `OneAccountPerCustomer`.

Routine for a new column or table:
1. Add the property or class.
2. Add keys, unique indexes, foreign keys, CHECKs, sizes and defaults in `Data/Configurations`. Use `Database/NorthBank.sql` as the checklist so nothing is lost.
3. `dotnet ef migrations add <Name>`, then `dotnet ef database update`.

## Rejected
- Keep the SQL script as the source of truth: no history, and the live database drifts from the script.
- Migrations that copy only the mapped tables with no constraints: they lose UNIQUE, CHECK and foreign keys. `TransactionRef` UNIQUE is the double-click guard in `TransferService`.

## Result
`Database/NorthBank.sql` is now only a checklist of the full target schema; it is not run. On 2026-12-05 the database was dropped and rebuilt from `InitialCreate` (only seeded test data was lost). Two things in the script are not yet in the model: columns not used by the code, and 30 tables. `HIGH_LEVEL_DESIGN.md` lists them.
