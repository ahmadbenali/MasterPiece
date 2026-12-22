# Run from NorthBank/ after editing docs/auth-notes.md or the transfers spec: python graphify-out/build_notes.py
# Writes notes.json: the concepts in those documents and the code they refer to.
import json

W = 'src_northbank_web_'
C = W + 'controllers_%scontroller_northbank_web_controllers_%scontroller'
acc, adm, cus, man = [C % (x, x) for x in ('account', 'admin', 'customer', 'manager')]
prog = W + 'program'
user = W + 'models_user_northbank_web_models_user'
ctx = W + 'data_northbankdbcontext_northbank_web_data_northbankdbcontext'
login = acc + '_login_f045c6'  # the POST Login action
svc = W + 'services_authservice_northbank_web_services_authservice'
isvc = W + 'services_iauthservice_northbank_web_services_iauthservice'
cust = W + 'models_customer_northbank_web_models_customer'
session = W + 'models_loginsession_northbank_web_models_loginsession'
dto = W + 'dtos_%s_northbank_web_dtos_%s'
tag = W + 'taghelpers_bodyroletaghelper_northbank_web_taghelpers_bodyroletaghelper'
js = W + 'wwwroot_js_'
SRC = 'docs/auth-notes.md'
P = 'docs_auth_notes'
nodes = [dict(id=P, label='auth-notes.md', file_type='document', source_file=SRC, source_location=None)]
edges = []


def edge(a, b):
    edges.append(dict(source=a, target=b, relation='references', confidence='EXTRACTED',
                      confidence_score=1.0, source_file=SRC, weight=1.0))


def note(key, label, why=None, links=(), kind='concept'):
    i = P + '_' + key
    n = dict(id=i, label=label, file_type=kind, source_file=SRC, source_location=None)
    if why:
        n['rationale'] = why
    nodes.append(n)
    edge(P, i)
    for l in links:
        edge(i, P + '_' + l[1:] if l.startswith('@') else l)


# decisions
note('cookie_authentication', 'Cookie authentication', 'Chosen over JWT: the browser loads Razor pages and sends cookies automatically. ASP.NET encrypts the ticket, so there is no signing key to manage.', [prog, login, '@jwt', '@httponly'])
note('jwt', 'JWT (considered, dropped)', 'First plan was a JWT in an HttpOnly cookie. Dropped before any JWT code was added.', ['@bankmanagement', '@localstorage'])
note('bankmanagement', 'BankManagement (old project)', 'Spring Boot + Node + React, JWT in localStorage. No roles, refresh token or logout. Hardcoded secrets in a public repo.')
note('database_first', 'Database-first decision', 'NorthBank.sql is the source of truth. Migrations would lose tables and CHECK constraints.', [user, ctx])
# built
note('user_entity', 'Step 1: User entity', None, [user, ctx])
note('password_hashing', 'Step 2: Password hashing and test users', 'Store a salted hash, never the password.', [prog, login, user])
note('cookie_setup', 'Step 3: Cookie authentication setup', '30 min sliding, HttpOnly, HTTPS only.', [prog, '@cookie_authentication'])
note('login_flow', 'Step 4: Login flow', 'One error message for every failure. Only local return URLs.', [login, svc + '_loginasync', W + 'views_account_login', js + 'signin', '@claims', '@password_hashing'])
note('role_protection', 'Step 5: Role protection', None, [adm, cus, man, acc + '_accessdenied', '@claims', '@authorize_allowanonymous'])
note('logout', 'Step 5: Logout', 'SignOutAsync deletes the cookie.', [acc + '_logout', js + 'workspace'])
# fixed
note('missing_database_bug', 'Fixed: missing database crash', 'Run NorthBank.sql.', [prog, '@database_first'])
note('readonly_services_bug', 'Fixed: read-only service collection', 'AddAuthentication was after builder.Build().', [prog, '@cookie_setup'])
note('logout_cookie_bug', 'Fixed: cookie stayed after logout', 'Two click handlers: the second navigation cancelled /account/logout.', [js + 'workspace', '@logout'])
# built later
note('wrong_password_limit', 'Step 6: Wrong-password limit', '5 failed tries lock the account for 15 minutes. Saved as failed first so simultaneous tries cannot skip the limit.', [svc + '_loginasync', session, ctx, '@loginsessions'])
note('patterns', 'Step 7: DTO, service layer, dependency injection', 'No repository pattern: EF Core already is one.', [svc, isvc, acc, dto % ('logindto', 'logindto'), dto % ('userdto', 'userdto')])
note('signup', 'Step 8: Sign-up', 'Users and Customers rows in one transaction. Role fixed to Customer. Duplicate email refused by SQL UNIQUE.', [svc + '_registerasync', acc + '_register', cust, dto % ('registerdto', 'registerdto')])
note('manager_pages', 'Step 9: Manager pages', 'The server checks the role. JavaScript only shows menu links.', [tag, adm + '_rules', man, js + 'admin_shell', '@role_protection'])
note('manager_blank_bug', 'Fixed: blank manager page', 'Endless reload: manager-access.js sent /manager to /admin and the server sent it back.', [man, '@manager_pages'])
note('two_factor', '2FA (parked, not in code)', 'Email code after the password. Designed and tested in a copy. Parked to build the core idea first.', [acc + '_verification', svc + '_loginasync'])
note('loginsessions', 'LoginSessions table')
note('not_built', 'Not built: forgot password, email verification, IP limit', None, [acc + '_customerlogin'])
# concepts learned
note('stateless_http', 'HTTP is stateless', 'Every request must carry proof of who you are.', ['@cookie_authentication'], 'rationale')
note('localstorage', 'Cookie vs localStorage', 'localStorage is never sent automatically.', ['@cookie_authentication'], 'rationale')
note('httponly', 'HttpOnly cookie', 'Sent with requests, but JavaScript cannot read it.', [prog], 'rationale')
note('claims', 'Claims', 'Facts inside the cookie. Authorize reads the role claim.', [login], 'rationale')
note('authorize_allowanonymous', 'Authorize and AllowAnonymous', 'AllowAnonymous always overrides Authorize.', [adm + '_login'], 'rationale')
note('di_scope', 'DI scope', 'Startup code has no request, so it opens its own scope.', [prog, ctx], 'rationale')
note('constructor_injection', 'Constructor injection', 'Primary and classic constructors do the same job.', [acc, '@di_scope'], 'rationale')

# fraud detection and transfers
SRC = 'docs/superpowers/specs/2026-11-24-transfers-design.md'
AUTH, P = P, 'docs_transfers_design'
nodes.append(dict(id=P, label='2026-11-24-transfers-design.md', file_type='document', source_file=SRC, source_location=None))
note('core_idea', 'Core idea: multi-LLM fraud detection', 'A transfer gets a fraud score and three LLM opinions (Falcon, Llama, Mistral). An agent compares them and a person decides.', [adm + '_assessment', adm + '_decision', adm + '_flagged'])
note('build_order', 'Build order', '1 accounts and transfers, 2 risk score and hold, 3 three LLMs, 4 agent pages, 5 Was this you?', ['@core_idea', '@accounts_transfers'])
note('approach_b', 'Approach B (picked): rules first, AI where needed', 'A sends first and checks too late. C makes every transfer wait and stops when the AI is down.', ['@core_idea', '@risk_levels'])
note('risk_levels', 'Three risk levels', 'Low: completed. Medium: completed, AI reviews afterwards. High: on hold until an agent decides. Held money leaves the balance and returns if rejected.', ['@small_fraud'])
note('small_fraud', 'Small-amount fraud', 'Raised by the user. The score uses behavior (new recipient, speed, daily total, wrong passwords, many customers paying one new recipient), not only the amount.', [session])
note('llm_hosting', 'Open: Ollama or cloud for the LLMs', 'Decided in piece 3. Ollama runs on the PC (RTX 3070, one 7-8B model at a time). Cloud costs money and sends data out.', ['@core_idea'])
note('accounts_transfers', 'Piece 1: accounts and transfers (done 2026-11-30)', 'Sign-up opens a Checking account with 0. External banks are simulated. Every transfer is Completed until piece 2.', [cus + '_transfer', cus + '_accounts', js + 'transfer', svc + '_registerasync', ctx, '@transfer_rules'])
note('transfer_rules', 'Transfer rules that must hold', 'Ownership from the cookie, never below zero, all or nothing, no double send (one-time TransactionRef), daily limit checked while the row is locked.', [cus + '_transfer', cust])
acct = W + 'models_account_northbank_web_models_account'
tsvc = W + 'services_transferservice_northbank_web_services_transferservice'
note('task1_accounts', 'Task 1: real accounts (done 2026-11-30)', 'Account.Open is the one factory for new accounts: number NB + customer id (8 digits) + 01 Checking / 02 Savings, daily limit 2500. Sign-up opens a Checking account in its transaction. Development startup gives customers without an account one; the test customer gets Checking 8250 as an OPEN- deposit transaction.', [acct, acct + '_open', W + 'models_transaction_northbank_web_models_transaction', tsvc + '_getaccountsasync', svc + '_registerasync', cus + '_accounts', dto % ('accountdto', 'accountdto'), '@accounts_transfers'])
note('iban_bug', 'Fixed: only one account could exist', 'Accounts.Iban was NULL UNIQUE, and SQL Server UNIQUE allows a single NULL. Now a filtered unique index (WHERE Iban IS NOT NULL). The only schema change in piece 1.', [acct, '@task1_accounts', AUTH + '_database_first'])
note('one_account', 'One account per customer (user decision)', 'Checking OR Savings, chosen at sign-up (RegisterDto.AccountType). SQL unique index UX_Accounts_OneCustomer. The Task 1 test Savings 4200 was deleted. No transfers between own accounts.', [acct, svc + '_registerasync', dto % ('registerdto', 'registerdto'), W + 'views_account_login', '@task1_accounts', '@transfer_rules'])
bene = W + 'models_beneficiary_northbank_web_models_beneficiary'
note('task2_rules', 'Task 2: transfer rules (done 2026-11-30)', 'TransferService.SendAsync: checks the form again, cleans the number, changes both balances with conditional UPDATEs locking the lower AccountId first (no deadlocks), daily limit while the row is locked, saves the Beneficiary, a Debit row and for NorthBank a Credit row (TC-). UNIQUE TransactionRef stops double sends. Returns null when sent or the reason it was refused.', [tsvc + '_sendasync', dto % ('transferdto', 'transferdto'), bene, W + 'models_transaction_northbank_web_models_transaction', '@transfer_rules', '@one_account'])
note('deadlock_fix', 'Fixed: opposite transfers blocked each other', 'A to B and B to A at the same moment locked the accounts in opposite order; 16 of 20 failed. Locking the lower AccountId first made 20 of 20 pass. A remaining deadlock is caught through GetBaseException and shown as Please try again.', [tsvc + '_sendasync', '@task2_rules'])
note('cash_desk', 'Cash desk: staff only (decided, not built)', 'Deposits and withdrawals are done by an agent or manager for a customer, with a reason in AuditLog. A customer deposit button would create money from nothing. The old BankManagement code was not copied: no owner check, race on the balance.', ['@accounts_transfers', '@core_idea'])
note('task3_page', 'Task 3: transfer page (done 2026-11-30)', 'GET shows the account, a fresh one-time reference and the latest 50 transactions. POST checks the anti-forgery token, calls SendAsync, and on success redirects (Post/Redirect/Get) so a refresh cannot send again; on refusal it shows the reason and keeps what was typed. The review popup Confirm button calls form.submit(). The overview shows the last 3 transactions.', [cus + '_transfer', tsvc + '_gettransferpageasync', tsvc + '_gethistoryasync', dto % ('transferpagedto', 'transferpagedto'), dto % ('transactiondto', 'transactiondto'), js + 'transfer', cus + '_index', '@task2_rules'])
note('overview_fix', 'Fixed: new customer saw sample money', 'The overview page had 8250 and 4200 typed into the HTML. Now it shows the logged-in customer name and balances. Its recent activity and cards are still sample data.', [cus + '_index', tsvc + '_getaccountsasync', '@task1_accounts'])
edge(P + '_core_idea', AUTH + '_database_first')

# where we stopped (read first in a new session)
SRC = 'docs/STATUS.md'
P = 'docs_status'
nodes.append(dict(id=P, label='STATUS.md (where we stopped)', file_type='document', source_file=SRC, source_location=None))
note('done', 'Done: auth and piece 1 (committed e28b6d2)', 'Auth, sign-up, one account per customer, transfer rules and transfer page. All tested by the user.', ['docs_transfers_design_accounts_transfers', 'docs_transfers_design_task3_page', AUTH + '_login_flow'])
note('next', 'Next: piece 2 risk score OR cash desk (user chooses)', 'Piece 2 sets the transfer status where SendAsync says "piece 2 decides the status here". Cash desk needs a short design first.', [tsvc + '_sendasync', 'docs_transfers_design_risk_levels', 'docs_transfers_design_cash_desk'])
note('fraud_rules', 'Fraud rules page: three editable limits (2026-12-21, decision 009)', 'A manager changes hold score, large amount and fast transfers on /admin/rules. One row in FraudRules, read by SendAsync for every transfer; Version stops an old page overwriting a newer change; each change is an AuditLog row with old value, new value and reason. The points of each rule stay in RiskScorer.', [tsvc + '_sendasync', '@how_we_work'])
note('staff_badge', 'Staff credentials page (2026-12-21)', 'Read only: the logged-in admin or manager sees their own details from Users and their latest 10 tries from LoginSessions. No Staff table: security key, clearance level and station were invented and removed.', [svc + '_loginasync', '@how_we_work'])
note('history_page', 'Customer History page (2026-12-21)', 'Every transaction of the logged-in customer, 25 on a page, newest first, with search by description or reference and money in or out. The Transfer page keeps its short list of the latest 50 and links here.', [tsvc + '_gethistoryasync', cus + '_history', '@how_we_work'])
note('spending', 'Spending insights: the customer chooses the category (2026-12-21, decision 010)', 'Required on the transfer form, remembered per recipient, changeable on History. Money out is completed debits; money in is completed credits without refunds and the opening deposit. Savings rate is (in - out) / in for this UTC month.', [tsvc + '_sendasync', cus + '_insights', '@history_page'])
note('subscriptions', 'Subscriptions: paid automatically every month (2026-12-21, decision 011)', 'Demo companies are normal NorthBank accounts. SubscriptionWorker pays what is due each minute through SendAsync. A random PaymentKey plus the date makes one reference per payment, so it is never paid twice and nobody can guess it. UTC dates; one payment after downtime.', [tsvc + '_sendasync', cus + '_subscriptions', '@spending'])
note('customer_profile', 'Customer Profile page (2026-12-22, decision 012)', 'Display name, phone, photo and password are saved; full name and email are read only, because recipients see the full name. The photo is a 256 x 256 PNG made in the browser, stored in UserPhotos and shown only to its owner.', [svc + '_loginasync', cus + '_profile', '@staff_badge'])
note('security_page', 'Customer Security page: logins and own limits (2026-12-22, decision 013)', 'The LoginSessions id is in the cookie and IsActiveAsync checks it on every page, so a login can be ended from another device or by a new password. The customer sets limits stricter than the bank limit; SendAsync checks them, and the fraud rules keep using the bank limit.', [svc + '_loginasync', tsvc + '_sendasync', cus + '_security', '@customer_profile'])
note('debit_card', 'Customer debit card: freeze and settings (2026-12-22, decision 014)', 'One card per account, only the last 4 digits exist. Freezing is immediate, unfreezing and settings need the password. Nothing checks the card yet because there are no card payments.', [cus + '_freezecard', cus + '_savecardsettings', '@security_page'])
note('atm_page', 'Customer ATM page: locations and map (2026-12-22, decision 015)', 'One Atms table with demo locations. The server decides open or closed in Jordan time, the map is an OpenStreetMap iframe, and the nearest place is calculated in the browser.', [cus + '_atm', '@debit_card'])
note('open', 'Open: LLM hosting, 2FA parked', 'Ollama on the PC or a cloud API, decided before piece 3. 2FA only when asked.', ['docs_transfers_design_llm_hosting', AUTH + '_two_factor'])
note('how_we_work', 'How we work with the user', 'Junior developer. Explain Why, How, What. Test in a scratch copy with a throwaway LocalDB first, then apply and tell the user how to test. Design, approval, plan, then code. Commit only when asked. Update docs, STATUS.md and graphify after each feature.', ['@done'])
edge(P, 'docs_transfers_design')
edge(P, AUTH)

P = AUTH
SRC = 'docs/auth-notes.md'
flow = dict(id='cookie_auth_flow', label='Cookie auth flow',
            nodes=[P + '_' + k for k in ('login_flow', 'claims', 'cookie_setup', 'role_protection', 'logout')],
            relation='participate_in', confidence='EXTRACTED', confidence_score=1.0, source_file=SRC)
with open('graphify-out/notes.json', 'w', encoding='utf-8') as f:
    json.dump(dict(nodes=nodes, edges=edges, hyperedges=[flow]), f, indent=1)
