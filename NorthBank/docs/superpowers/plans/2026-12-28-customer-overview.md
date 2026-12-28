# Customer 360 page: plan

**Spec:** `../specs/2026-12-28-customer-overview-design.md`

Build and test in a scratch copy with a throwaway database. No commit until the user asks.

- [x] **1. Service, test first.** `Task<CustomerOverviewDto?> ICustomerOverviewService.GetAsync(int customerId)` in `CustomerOverviewService`; null = not a customer. Tests in `CustomerOverviewTests`: numbers count the right transfers, no data of another customer, incoming money is shown and pot moves are not, only staff actions are listed, the ID is masked, no card works, staff and unknown ids give null.
- [x] **2. Page and links.** `AdminController.Customer(int id)`, `Views/Admin/Customer.cshtml`, `SetCustomerActive(..., bool backToCustomer = false)`, `TransferCaseDto.SenderId`, links on Management and Investigation. Investigate links only on sent transfers.
- [x] **3. Help article, STATUS.md, all tests, and a click-through** as agent, manager and customer, in both themes and at phone width.
