-- 020_booking_contact.sql
-- Đặt hộ (ROADMAP 7.3): the person SàiHành contacts about an order may differ from the account that books and pays.
-- Run AFTER 019.
--
-- * All three NULL (every existing order): contact the account holder (users.full_name / phone / email), as before.
-- * Name and phone are set together (CHECK below); email is optional because many travellers do not use one.
-- * The account holder stays the owner and payer (bookings.customer_id): only they see and manage the order.
--   Booking emails go to both the account email and contact_email, once when they are the same address.
-- * Contact details are personal data: they are shown only to the owner and to staff in scope, never logged.
--
-- Not re-runnable (ADD COLUMN fails the second time); run once per database.

SET NAMES utf8mb4;

ALTER TABLE bookings
  ADD COLUMN contact_name VARCHAR(160) NULL AFTER selling_branch_id,
  ADD COLUMN contact_phone VARCHAR(30) NULL AFTER contact_name,
  ADD COLUMN contact_email VARCHAR(254) NULL AFTER contact_phone,
  ADD CONSTRAINT chk_bookings_contact CHECK (
    (contact_name IS NULL AND contact_phone IS NULL AND contact_email IS NULL)
    OR (contact_name IS NOT NULL AND contact_phone IS NOT NULL));
