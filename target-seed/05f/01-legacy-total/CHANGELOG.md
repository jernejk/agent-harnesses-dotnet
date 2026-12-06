# Orders releases

## 1.6.0

`GET /orders/{id}/total` returns the numeric amount payable as `total`, along
with `orderId` and `currency` (AUD). Missing orders return 404.

## 1.4.1

Imported order lines can be marked GST-exempt. Apply the customer discount to the entire subtotal.
Charge 10% GST on the discounted value of taxable lines. Keep full precision through discount and
GST calculations, then round the amount payable once to cents, with midpoint ties away from zero.
Unlisted or absent customer tiers pay list price. Gold and silver rates are unchanged.
