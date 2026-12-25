-- 028_refund_control.sql
-- Refund control (26/12/2026):
--   * created_by_user_id / resolved_by_user_id / resolved_at: who queued a refund and who closed it (NULL creator =
--     the customer's own cancellation or the system, e.g. a late VNPAY payment).
--   * policy_amount: what the fee table gives back; a refund above it waives part of the fee, so the person who
--     marks it refunded must differ from its creator. NULL when no fee table applies (hotels, flights chosen by
--     staff), which is treated the same way when a staff member created it.
--   * retry_of_refund_id: a failed refund created again points at the old one; UNIQUE, so each failed refund is
--     retried at most once (a failed retry can itself be retried).
-- Existing refunds keep NULL in the new columns: they are treated as created by the system.
-- Run inside the application database, after 027:
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/028_refund_control.sql

ALTER TABLE refunds
  ADD COLUMN created_by_user_id BIGINT UNSIGNED NULL COMMENT 'Staff who queued it; NULL = customer or system',
  ADD COLUMN resolved_by_user_id BIGINT UNSIGNED NULL COMMENT 'Staff who marked it refunded or failed',
  ADD COLUMN resolved_at DATETIME(6) NULL COMMENT 'UTC',
  ADD COLUMN policy_amount DECIMAL(15,2) NULL COMMENT 'Refund the fee table gives; NULL when none applies',
  ADD COLUMN retry_of_refund_id BIGINT UNSIGNED NULL COMMENT 'The failed refund this one creates again',
  ADD CONSTRAINT fk_refunds_created_by FOREIGN KEY (created_by_user_id) REFERENCES users (id),
  ADD CONSTRAINT fk_refunds_resolved_by FOREIGN KEY (resolved_by_user_id) REFERENCES users (id),
  ADD CONSTRAINT fk_refunds_retry_of FOREIGN KEY (retry_of_refund_id) REFERENCES refunds (id),
  ADD UNIQUE KEY uq_refunds_retry_of (retry_of_refund_id);
