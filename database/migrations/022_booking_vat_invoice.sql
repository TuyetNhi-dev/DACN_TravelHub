-- 022_booking_vat_invoice.sql
-- Hóa đơn VAT cho doanh nghiệp: the company details a customer gives for an order, and the staff record of the
-- invoice issued on the external e-invoice software (this system does not issue e-invoices itself). Run AFTER 021.
--
-- * invoice_company_name / tax_code / address / email: all four set together, or all NULL (no invoice asked).
--   Tax code: 10 digits, or 10 digits + "-" + 3 digits for a dependent unit (checked by the backend).
-- * invoice_number / invoice_issued_at: set together by staff once the invoice is issued, only on a paid order
--   that asked for one. After that the customer can no longer change the company details.
-- * Company details are business data, shown to the owner and to staff in scope; never logged.
--
-- Not re-runnable (ADD COLUMN fails the second time); run once per database.

SET NAMES utf8mb4;

ALTER TABLE bookings
  ADD COLUMN invoice_company_name VARCHAR(255) NULL AFTER contact_email,
  ADD COLUMN invoice_tax_code VARCHAR(14) NULL AFTER invoice_company_name,
  ADD COLUMN invoice_address VARCHAR(400) NULL AFTER invoice_tax_code,
  ADD COLUMN invoice_email VARCHAR(254) NULL AFTER invoice_address,
  ADD COLUMN invoice_number VARCHAR(50) NULL AFTER invoice_email,
  ADD COLUMN invoice_issued_at DATETIME(6) NULL COMMENT 'UTC' AFTER invoice_number,
  ADD CONSTRAINT chk_bookings_invoice_request CHECK (
    (invoice_company_name IS NULL AND invoice_tax_code IS NULL AND invoice_address IS NULL AND invoice_email IS NULL)
    OR (invoice_company_name IS NOT NULL AND invoice_tax_code IS NOT NULL AND invoice_address IS NOT NULL
        AND invoice_email IS NOT NULL)),
  ADD CONSTRAINT chk_bookings_invoice_issued CHECK (
    (invoice_number IS NULL AND invoice_issued_at IS NULL)
    OR (invoice_number IS NOT NULL AND invoice_issued_at IS NOT NULL AND invoice_tax_code IS NOT NULL)),
  ADD INDEX ix_bookings_invoice_pending (invoice_issued_at, invoice_tax_code);
