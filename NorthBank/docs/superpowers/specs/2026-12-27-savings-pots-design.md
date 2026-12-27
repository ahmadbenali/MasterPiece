# Savings pots: design

Approved by the user on 2026-12-27 ("Build with defaults").

## Goal

A customer makes a pot with a name and a goal ("Laptop, $800"), moves money in and out, and sees the progress.

## Approaches

1. **A `SavingsPots` table with its own balance (chosen).** The money leaves `Accounts.Balance`, so nothing can spend it.
2. A pot as a second account. Rejected: decision 003, one account per customer.
3. Reserve a part of the account balance. Rejected: every place that spends money would need an extra check.

## Decisions by the user

- Deleting a pot returns its money to the account. No PIN for a move. A pot can go past its goal. Up to 10 open pots.
- Own page `/customer/pots`, linked from Accounts and Overview, not in the top menu.

## Decisions by Claude

- One `Transactions` row per move (`PotIn`, `PotOut`, column `PotId`). The account is always locked before the pot.
- Two open pots cannot have the same name (unique index). It also stops a double click on Create.
- Moves are shown on History under All only, without a category. They are not in Insights and not on the staff pages.
- Staff see the total in pots beside the balance on Customers & accounts.

## Not included

Changing a name or goal, automatic saving, interest, a message on the bell for a move.
