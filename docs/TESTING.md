# GadgetHub testing guide

## Automated tests

```bash
dotnet test GadgetHub.Tests
```

The xUnit project uses the EF Core InMemory provider, so it needs no SQL Server. It covers:

| File | What it checks |
| --- | --- |
| `AuthTests.cs` | Password login and the legacy hash upgrade, wrong passwords, customer sessions (expired and deactivated accounts), admin sessions, login lockout, registration validation, signing out other devices on password change |
| `DistributorTests.cs` | The distributor API key rule: only catalogue reads are open; orders, quotations and writes need the key, and without a configured key only Development is open |
| `ProductAdminTests.cs` | Product sync upsert with shared IDs, and admin product validation |
| `DistributorPortalTests.cs` | Distributor portal login, wrong passwords, lockout and logout |
| `AdminAccountTests.cs` | Extra admin accounts: sign-in, only the main admin can manage them, password rules, lockout (customer emails never count), deactivating or resetting a password signs the admin out, logout; customer activate/deactivate |
| `SoftDeleteTests.cs` | Deleted orders disappear from queries, and deleted customers are anonymized and hidden |

CI runs these tests on every push.

## Manual test checklist

Run all five services (see [SETUP.md](SETUP.md)), then work through each flow.

### Customer

- [ ] Register at `/Register`, then log in at `/Login`.
- [ ] On `/Products`, type in the search box. Results come from `/api/Product/search` and update as you type. Category tiles still filter. The sort dropdown reorders results and the count updates.
- [ ] The home page shows **Top Picks** (best sellers, filled with in-stock products) and the **Our Vendor Network** section.
- [ ] A product page shows its **Specifications**, or "Specifications will be available soon" when none are set.
- [ ] At checkout, enter a different address and phone. The order details page shows them under **Delivery information**, and so does the distributor's order.
- [ ] On the dashboard, the **My Orders** status filter shows only active, delivered or cancelled orders.
- [ ] Add items to the cart, then log in from another browser. The same cart appears there (server-side cart).
- [ ] Remove an item in one browser and reload the other. The item is gone there too.
- [ ] At checkout, the order summary shows an estimated delivery date range and the delivery days for each item.
- [ ] With more than 12 products, `/Products` shows 12 per page with **Previous**, page numbers and **Next**. Searching, changing category or sorting goes back to page 1.
- [ ] Check out. The confirmation screen shows the order number and **Track This Order** opens `/OrderTracking?order=...`.
- [ ] On `/Dashboard`, **View Details** opens `/OrderDetails?id=...` with the progress steps, items, expected dates and actions.
- [ ] On `/Dashboard`, **Cancel Order** works before the order ships and is hidden once it has shipped.
- [ ] Change password, update address and delete account from the account settings.
- [ ] Send a message from `/Contact`. When logged in, your previous messages and any admin replies show below the form.

### Admin (`/AdminDashboard`)

- [ ] The overview shows stats, the revenue chart, recent orders, **Top Products** and **Distributor Health** (Refresh re-checks).
- [ ] Products: add, edit and delete a product. The result message lists each distributor's sync result.
- [ ] Products: set **Shop shows** to a distributor. The storefront then shows that distributor's price, and new orders use it. If that distributor is out of stock, the best offer is used instead. **Auto** goes back to the best offer.
- [ ] Products: untick **Visible**. The product disappears from the shop, search and product pages, and can't be ordered.
- [ ] Orders: **View Details** opens the order page, with the distributors fulfilling each item. Change the status there or from the list.
- [ ] Orders: **Delete** appears only for cancelled, delivered or failed orders. A deleted order disappears from all lists and stats.
- [ ] Products: add or edit a product's **Specifications** (one `Name: Value` per line). They appear on the product page.
- [ ] Customers: view a customer, and edit them. **Deactivate** signs the customer out and blocks login; **Activate** lets them back in.
- [ ] Admins (main admin only): **Add Admin** with a name, email and password (8+ characters). Sign out, then sign in with the new account on `/Login`. The dashboard works, but the **Admins** menu item is hidden.
- [ ] Admins: untick **Account active** or set a new password for an admin. They are signed out at once. **Delete** removes the account.
- [ ] Customers: **Delete** erases their personal details and login, and removes them from the list. Their past orders are kept.
- [ ] Enquiries: filter by status, open an enquiry and reply. The reply appears for the customer on `/Contact`.
- [ ] Quotations: turn on **Manual distributor selection** and place an order as a customer. It shows as "Pending Selection". Pick a distributor for each product and click **Process Selected**. The order becomes "Confirmed".

### Distributor (`/DistributorPortal`)

- [ ] Log in with the distributor's `DistributorPortal:Passwords` value. A wrong password is rejected, and after five failures further attempts from your address are blocked for 15 minutes.
- [ ] The Orders tab lists that distributor's orders. Set an order to **Shipped**. When every distributor on the order has shipped, the customer's order shows "Shipped". Delivered works the same way.
- [ ] Orders the customer cancelled show as Cancelled and can't be changed.
- [ ] The Products tab lets you change price and stock and save. The storefront price reflects the change on the next load.

## API smoke tests

Swagger is enabled in Development for each API (`/swagger`). Useful endpoints:

| Endpoint | Auth |
| --- | --- |
| `GET /api/Product/search?q=iphone&category=all&sort=price-asc` | none |
| `GET /api/Product/top-picks?count=4` | none |
| `POST /api/Enquiry` | none (5 per email per hour) |
| `GET/PUT /api/Cart` | customer (`X-Session-Id`) |
| `POST /api/Order/{id}/cancel` | customer |
| `POST /api/Order/delivery-estimate` (body: `[{ "productId": 1, "quantity": 2 }]`) | none |
| `DELETE /api/Order/{id}` | admin (only cancelled, delivered or failed orders) |
| `DELETE /api/Customer/{id}` | admin (anonymizes the customer) |
| `PUT /api/Product/{id}/selection` (body: `{ "pinnedDistributor": "TechWorld", "isHidden": false }`) | admin |
| `GET /api/Admin/top-products`, `GET /api/Admin/distributor-health` | admin (`X-Admin-Session`) |
| `GET/PUT /api/Admin/settings/manual-selection` | admin |
| `POST /api/DistributorPortal/login` | none |
| `GET /api/DistributorPortal/orders` | distributor (`X-Distributor-Session`) |
