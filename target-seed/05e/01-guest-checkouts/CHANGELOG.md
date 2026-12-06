# Orders releases

## 1.6.0

Guest checkouts use customer ID zero. Imported orders can reference an account
which is missing from the local customer directory. In both cases the order
remains available at list price, with ordinary GST and exemption rules. A known
customer keeps their own tier discount. A missing order still returns 404.

## 1.4.1

Imported order lines can be marked GST-exempt. Apply the customer discount to the entire subtotal.
Charge 10% GST on the discounted value of taxable lines. Keep full precision through discount and
GST calculations, then round the amount payable once to cents, with midpoint ties away from zero.
Unlisted or absent customer tiers pay list price. Gold and silver rates are unchanged.
