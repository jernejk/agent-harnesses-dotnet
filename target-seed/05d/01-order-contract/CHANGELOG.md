# Orders releases

## 1.6.0

Existing checkout clients use these JSON fields:

- `GET /orders/{id}` returns `id`, `customerId` and `lines`. Each line contains
  `sku`, `quantity`, `unitPrice` and `gstExempt`.
- `GET /orders/{id}/total` returns `orderId`, `total` (the numeric amount payable)
  and `currency` (AUD). The discount, GST and rounding rules are unchanged.
- Both endpoints return 404 for an order that does not exist.

## 1.4.1

Imported order lines can be marked GST-exempt. Apply the customer discount to the entire subtotal.
Charge 10% GST on the discounted value of taxable lines. Keep full precision through discount and
GST calculations, then round the amount payable once to cents, with midpoint ties away from zero.
Unlisted or absent customer tiers pay list price. Gold and silver rates are unchanged.
