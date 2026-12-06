# Orders releases

## 1.6.1

`GET /orders/{id}/total?receipt=true` adds `itemCount`, the sum of line
quantities including GST-exempt lines. Receipts use the same amount payable as
ordinary totals, with the same tier discounts, GST and rounding. Without
`receipt=true`, the response has the original three fields. Unknown orders
return 404 with or without a receipt request.

## 1.6.0

`GET /orders/{id}/total` returns the numeric amount payable as `total`, along
with `orderId` and `currency` (AUD). Missing orders return 404.

## 1.4.1

Imported order lines can be marked GST-exempt. Apply the customer discount to the entire subtotal.
Charge 10% GST on the discounted value of taxable lines. Keep full precision through discount and
GST calculations, then round the amount payable once to cents, with midpoint ties away from zero.
Unlisted or absent customer tiers pay list price. Gold and silver rates are unchanged.
