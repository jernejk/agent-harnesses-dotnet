# Orders releases

## 1.6.0

Count units across all lines, including GST-exempt lines. At five units the volume
discount is 1%, and at ten units it is 2%. Both thresholds are inclusive. Below
five units there is no volume discount. Apply only the highest eligible volume
discount and add it to the customer's tier rate before calculating GST. Continue
rounding only the final amount payable.

## 1.4.1

Imported order lines can be marked GST-exempt. Apply the customer discount to the entire subtotal.
Charge 10% GST on the discounted value of taxable lines. Keep full precision through discount and
GST calculations, then round the amount payable once to cents, with midpoint ties away from zero.
Unlisted or absent customer tiers pay list price. Gold and silver rates are unchanged.
