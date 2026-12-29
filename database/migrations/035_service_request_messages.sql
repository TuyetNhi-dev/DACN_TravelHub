-- 035_service_request_messages.sql
-- "Trả lời khách": a plain conversation per consultation request, by email plus a history kept here.
-- * service_requests.user_id: the account that sent the request while signed in (NULL for guests and for every
--   older request). Only those customers see the request under "Yêu cầu của tôi" and can reply there; guests
--   only get the email and reply through the hotline.
-- * service_request_messages: what staff sent to the customer and what the customer answered. Kept apart from
--   service_request_notes on purpose: internal notes are never shown to a customer, messages always are.
--   email_status is for staff messages only (NULL for customer messages): no_address = the request has no email.
--   read_at = when the other side opened the request after this message (NULL = unread).
-- Run inside the application database, after 034 (take a backup first):
--   docker exec saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysqldump -uroot --single-transaction \
--     --routines saihanh_db' > .local/saihanh_db_before_035_$(date +%Y%m%d-%H%M%S).sql
--   docker exec -i saihanh-mysql sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" mysql -uroot saihanh_db' \
--     < database/migrations/035_service_request_messages.sql

ALTER TABLE service_requests
  ADD COLUMN user_id BIGINT UNSIGNED NULL COMMENT 'Signed-in sender; NULL = guest' AFTER request_code,
  ADD CONSTRAINT fk_service_requests_user FOREIGN KEY (user_id) REFERENCES users (id) ON DELETE SET NULL,
  ADD INDEX idx_service_requests_user (user_id, created_at);

CREATE TABLE service_request_messages (
  id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
  service_request_id BIGINT UNSIGNED NOT NULL,
  sender ENUM('staff','customer') NOT NULL,
  author_user_id BIGINT UNSIGNED NULL COMMENT 'Staff member or customer account; NULL if the account was removed',
  body VARCHAR(2000) NOT NULL COMMENT 'Plain text, shown as text (never as HTML)',
  email_status ENUM('sent','failed','no_address') NULL COMMENT 'Staff messages only',
  read_at DATETIME(6) NULL COMMENT 'UTC; when the other side opened the request',
  created_at DATETIME(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  CONSTRAINT fk_service_request_messages_request FOREIGN KEY (service_request_id) REFERENCES service_requests (id),
  CONSTRAINT fk_service_request_messages_author FOREIGN KEY (author_user_id) REFERENCES users (id)
    ON DELETE SET NULL,
  INDEX idx_service_request_messages_request (service_request_id, created_at),
  INDEX idx_service_request_messages_unread (sender, read_at, service_request_id)
) ENGINE=InnoDB;
