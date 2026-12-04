-- 021_promotion_conditions.sql
-- Mã giảm giá (coupons) on the promotions tables of 001, which no code used before. Run AFTER 020.
--
-- * promotions.min_order_total: the order (before discount) must reach this amount; NULL = no minimum.
-- * promotions.max_discount_amount: cap on a percent discount; NULL = no cap (a fixed discount is its own cap).
-- * promotions.per_customer_limit: how many live uses one customer may hold; NULL = unlimited.
-- * promotion_redemptions.released_at: set (once) when the order was closed BEFORE payment (hold expired,
--   withdrawn, partner refused) and its use was given back to the quota. A paid order that is cancelled later
--   keeps its use: the refund is computed on what was actually paid. NULL = the use still counts.
--
-- One code per order. Amounts are VND. Not re-runnable as a whole (ADD COLUMN fails the second time).

SET NAMES utf8mb4;

ALTER TABLE promotions
  ADD COLUMN min_order_total DECIMAL(15,2) NULL AFTER discount_value,
  ADD COLUMN max_discount_amount DECIMAL(15,2) NULL AFTER min_order_total,
  ADD COLUMN per_customer_limit SMALLINT UNSIGNED NULL AFTER quota,
  ADD CONSTRAINT chk_promotions_min_order CHECK (min_order_total IS NULL OR min_order_total >= 0),
  ADD CONSTRAINT chk_promotions_max_discount CHECK (max_discount_amount IS NULL OR max_discount_amount > 0),
  ADD CONSTRAINT chk_promotions_per_customer CHECK (per_customer_limit IS NULL OR per_customer_limit > 0);

ALTER TABLE promotion_redemptions
  ADD COLUMN released_at DATETIME(6) NULL COMMENT 'UTC' AFTER redeemed_at,
  ADD INDEX ix_promotion_redemptions_customer (promotion_id, customer_id, released_at),
  ADD INDEX ix_promotion_redemptions_booking (booking_id);
