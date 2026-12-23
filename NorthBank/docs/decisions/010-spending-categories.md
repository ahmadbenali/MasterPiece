Status: accepted (2026-12-21)

## Problem
Spending insights needs to know what a payment was for. The database only knew the amount and the recipient.

## Decision
- The customer chooses the category (user's choice). It is required on the transfer form, and a recipient used before gets the category from last time. History lets the customer set or correct it, so old payments can be sorted too.
- `SpendingCategories` has 8 seeded rows ("Friends & family" was added on 2026-12-21, migration `AddFriendsAndFamilyCategory`); "Other" is always shown last. `Transactions.CategoryId` may be empty: that means "Not sorted".
- Money out = completed debits. Held and rejected transfers do not count. Money in = completed credits without refunds and without the opening deposit, because neither is income.
- Savings rate = (money in - money out) / money in, for this UTC month. No money in means no rate.
- The category does not change the fraud score.

## Rejected
- Guessing from the recipient's name: a transfer to a person says nothing.
- Card payments with a shop type: a big feature the app does not have. It can fill the same column later.
- Budget cards: no budget is saved anywhere. Budgets are a separate feature.
