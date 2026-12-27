Status: accepted (2026-12-27)

## Problem
A customer wants to put money aside for a goal, such as "Laptop, $800", and see the progress. The money must not be spent by accident, and no money may be created or lost.

## Decision
- One table, `SavingsPots`: owner, name, goal, balance, status (Open, Closed). Money in a pot is not in `Accounts.Balance`, so transfers and subscriptions cannot spend it. They needed no change.
- Every move changes the account and the pot in one database transaction and writes one `Transactions` row on the account: type `PotIn` (Debit) or `PotOut` (Credit), with the new column `PotId`. The rule of decision 007 still holds: balance = credits minus debits. A pot's balance is its own debits minus its credits.
- Every method locks the account row first, by `AccountId`, and the pot second. So moves at the same moment wait for each other.
- A one-time reference (`PT-`) stops a double click, like `TX-` for transfers.
- A deleted pot is Closed, not removed, because old transactions point to it. Its money goes back to the account in the same transaction.
- A move is not spending, income or a transfer. `PotId == null` keeps it out of Insights, "Money in" and "Money out" on History, and the staff counts and live stream. The daily limit and the risk score already count only `Transfer`.
- Chosen by the user: no PIN for a move, a pot can go past its goal, 10 open pots, an own page linked from Accounts and Overview, and deleting returns the money.

## Rejected
- A pot as a second account: decision 003 allows one account per customer, and a pot would then have a number that others can pay.
- Only "reserving" part of the balance: every place that spends money would have to check it, and one forgotten check spends the pot.
- Calculating the pot from its transactions each time: slower, and the database could not refuse a pot below zero.

## Found while testing
The first version found the account by `CustomerId` in its UPDATEs. SQL Server then also locks the index row, and deleting a pot twice at the same moment ended in a deadlock. Locking by `AccountId`, as `TransferService` does, fixed it.

## Known limits
- Name and goal cannot be changed. No automatic saving and no interest.
- A subscription payment fails when the money it needs is in a pot.
- `AddSavingsPots.Down()` fails when a pot move exists, because the old type list does not know `PotIn` and `PotOut`.
