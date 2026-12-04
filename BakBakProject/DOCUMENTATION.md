# BAK BAK Boneless Fried Chicken - POS & Inventory System

Windows Forms (.NET) application with a SQL Server database (`BakBakDB`). Two roles: **Admin** and **Staff (cashier)**.

## 1. Setup
1. Run `AddFeatures.sql` in SQL Server Management Studio on `BakBakDB` (safe to run again; it only adds what is missing).
2. Set the connection string in `App.config` (server name, `Database=BakBakDB`).
3. Build and run. The first Admin sign-in creates a **recovery key** (shown once) for "Forgot password?".

## 2. What each role can do
| Area | Admin | Staff |
|---|---|---|
| Sell: menu cards, cart, notes, hold/recall, discount (Senior/PWD 20% or custom), payment (cash/GCash/card), change, receipt | - | yes |
| Orders: today or any past day, reprint receipt, refund an item, void an order (reason required) | - | yes |
| Dashboard: totals, low stock, recent products, today's sales, best seller, sales trend | yes | - |
| Products, Suppliers, Users, Categories: add, edit, archive (restore from Settings > Archive (one tab each for Products, Suppliers, Categories, Users)), restock, record wastage | yes | - |
| Reports (11): products, low stock, expiring, sales by day / product / cashier, stock movements, activity log, day closings, wastage, reorder list. Date range and cashier filters, print/PDF, CSV | yes | - |
| Settings: prices (also by %), store/receipt details, general options, backup/restore, CSV import, archive/restore, end-of-day close | yes | - |
| Change own password, own profile (name menu, top right) | yes | yes |

## 3. Data integrity (how the numbers stay correct)
- **Placing an order is one database transaction.** Stock is re-checked with a lock, prices are read from the database (not from the screen), the discount and total are computed on the server side of the app, and the order and its lines are saved together or not at all.
- **Stock** is deducted by a database trigger when order lines are inserted. Voids and refunds put stock back. Restocks, wastage, voids, refunds and product edits each write a **Stock Movement** row, so manual stock changes can be traced.
- **Voided orders** are kept (marked Voided) and excluded from sales totals. Refunds keep the original sale and record the refunded amount.
- **Nothing is ever deleted.** "Delete" on a product, supplier, user or category **archives** it: the row stays in the database (flagged `IsArchived`, with who archived it and when), is hidden from every list, menu, sign-in and current report, and can be restored in Settings > Archive (one tab each for Products, Suppliers, Categories, Users). Past sales, stock history and the activity log keep their names. Archiving a category archives its products; a supplier with active products can't be archived.
- **End-of-day close** compares counted cash with the day's cash sales and stores the result.

## 4. Security
- Passwords are never stored in plain text: PBKDF2 with a random salt per user.
- **Lockout:** 5 wrong passwords lock the account for 5 minutes (stored in the database, so restarting the app does not reset it).
- **Role separation:** staff cannot open the Admin screens.
- **Recovery:** admin recovery key (only its hash is stored; it is used up after one reset).
- **Auto sign-out** after inactivity (default 10 minutes, adjustable in Settings > General).
- **Activity Log:** sign-ins, price changes, voids, refunds, restocks, wastage, backups, setting changes (who, what, when).
- All database values are passed as SQL parameters (no string-built queries from user input).
- Unexpected errors are caught, explained in plain words and written to `%AppData%\BakBak\errors.log`.

## 5. Backup
- Manual backup/restore from Settings > Data & backup; optional automatic daily backup when an admin signs in (keeps the 7 newest).
- Backups are written by SQL Server, so the folder must be writable by the SQL Server service.

## 6. Settings stored on each computer
`%AppData%\BakBak\store.ini`: store name/address/footer for receipts, auto sign-out minutes, refresh interval, receipt and alert options. These are per computer by design (each till can have its own).

## 7. Suggested test run (for a demonstration)
1. Sign in as Admin, check the dashboard, add a product and a supplier, restock an item.
2. Change a price in Settings; sign in as Staff and see the new price on the menu card.
3. Sell two items with a Senior/PWD discount, pay cash, check the change and the receipt.
4. Refund one item, then void another order; look at Orders, the Stock Movements report and the Activity Log.
5. Enter 5 wrong passwords to show the lockout; use "Forgot password?" with the recovery key.
6. Run End-of-day close, then Reports > Sales by Day and print one report.
7. Back up the database, then restore it.

## 8. Known limits (honest scope)
- Online payment (GCash/card) is recorded as a payment method only; there is no payment-gateway integration.
- One shop, one database; there is no multi-branch sync.
- Backups and restores run on the SQL Server machine.

## Profiles
- **My profile...** (click your name, top of any screen): name, username, role, status, last sign-in, today's orders/sales/voids, last-7-day and all-time sales, your 10 most recent actions, and Change password.
- **Users > View** (admin): the same profile for any user, read-only.

## Recovery key (admin and staff)
Everyone gets a recovery key on first sign-in. "Forgot password?" on the sign-in screen works with username + key for both roles. Keys are stored only as a hash, so a lost key cannot be shown again: **name menu > Recovery key...** makes a new one (the old one stops working).

## Stay signed in
If the program is closed without logging out, the next start signs the same person back in (Settings > General can turn this off). A random token is kept in `%AppData%\BakBak\session.dat`; only its hash is in `Users.SessionHash`. Logout, the idle timeout, a password change or reset, archiving/deactivating the user, or 7 days unused all end it. A sign-in on another computer replaces this one's saved session.

## Reports (tabs)
One tab per report: Products, Low Stock, Expiring, Reorder, Sales by Day / Product / Cashier, Stock Movements, Wastage, Day Closings, Activity Log. Category, Supplier, date range and cashier are shared filters above the tabs; filters that do not apply to the open tab are greyed out and a note says which ones are used. Print / PDF and Export CSV act on the open tab.

## Product status and stock
Status follows stock: stock above 0 is always Available and stock 0 is always Out of Stock (also enforced by a database trigger). Discontinued is the only status set by hand. Stock is shown in the Products list (red when at or below the minimum), on every menu card ("12 in stock") and in Settings > Menu.

## Warnings and reminders
Pop-ups ask before risky saves: zero price, a price change over 50%, discontinuing or marking out of stock an item, an expiry date already passed, a very large restock (500+), writing off all stock. Reminders (no blocking) appear for low stock and for expiry within 7 days. Wastage can't exceed the stock on hand.

## Layout
The sign-in screen stays centered when maximized. Stock labels on the menu are placed only where they overlap nothing (below or left of the price); otherwise stock appears as a tooltip on the price.

## Review fixes
- Editing a product no longer overwrites stock that changed while the dialog was open (orders sold in between are kept) unless you actually change the stock number.
- An admin setting a new password for a user also ends that user's saved sign-in.
- Lists keep their scroll position and selected row when they refresh.
- Status colours in Products: green Available, red Out of Stock, grey Discontinued. The out-of-stock / low-stock reminders show only when the stock number was changed.
- Voiding an order that had a partial refund now restocks only what was not already refunded (before, the refunded items were counted twice).
- An order with the same product on two cart lines is checked against stock as one total.

## Reports: charts and headline numbers
Each report tab shows a chart and four headline numbers above the table, worked out from the same filters: Products (status donut, stock value), Low Stock (lowest items), Expiring (days left), Reorder (suggested quantities), Sales by Day (revenue line, best day, average order), Sales by Product (top products), Sales by Cashier, Stock Movements (units by reason), Wastage (reason donut, value lost), Day Closings (over/short per closing), Activity Log (actions by type).

## Settings > General (this computer)
Till: start as Take-out, receipt after order, Senior/PWD %. Stock and prices: default minimum stock, expires-soon days, reorder multiple, big-restock and big-price-change confirmations, admin sign-in summary. Sign-in and security: idle sign-out, stay signed in and for how many days, lock after N wrong passwords for N minutes, shortest password. Screens: refresh interval. "Restore defaults" resets the tab. Stored in %AppData%\BakBak\store.ini.

## Database setup script
`BakBakDB_FullSetup.sql` creates the whole database (tables, constraints, indexes, views, triggers) and starter data: an `admin` account (password `admin123`, change it), categories, a supplier and the 73-item menu with placeholder prices. It can be run on an existing database too: it only adds what is missing. `AddFeatures.sql` remains as the small upgrade-only script.

## Reports: period and dates
The Period box (All dates, Today, Last 7 days, Last 30 days, This month, Custom) fills From and To and refreshes the report straight away; editing either date by hand switches to Custom and also refreshes. Dates apply to the time-based reports (sales, stock movements, wastage, day closings, activity log); on the product-list reports they are greyed out. The cashier filter was removed (Sales by Cashier shows everyone side by side).

## Archive filters
Settings > Archive has Search, Archived by, From/To dates and Clear above the four tabs; the filters apply to every tab and the tab counts follow them.
