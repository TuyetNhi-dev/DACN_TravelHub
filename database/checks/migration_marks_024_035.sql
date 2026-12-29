-- migration_marks_024_035.sql
-- READ-ONLY, information_schema only. One row per migration 024–035 of the CURRENT database (USE <db> first):
-- the migration and 1 when the object it creates exists, 0 when it does not. 002–023: migration_status.sql.
-- Usage: mysql -N ... <db_name> < database/checks/migration_marks_024_035.sql

SELECT '024_stats_indexes', COUNT(*) > 0 FROM information_schema.STATISTICS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'payments' AND INDEX_NAME = 'idx_payments_status_paid'
UNION ALL SELECT '025_tour_operations', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'tour_departures' AND COLUMN_NAME = 'meeting_point'
UNION ALL SELECT '026_departure_sales_close_days', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'tour_departures' AND COLUMN_NAME = 'sales_close_days'
UNION ALL SELECT '027_partner_payment_deadline', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'bookings' AND COLUMN_NAME = 'payment_due_at'
UNION ALL SELECT '028_refund_control', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'refunds' AND COLUMN_NAME = 'created_by_user_id'
UNION ALL SELECT '029_partial_cancel', COUNT(*) > 0 FROM information_schema.TABLES
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'booking_changes'
UNION ALL SELECT '030_date_change', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'booking_changes' AND COLUMN_NAME = 'to_departure_id'
UNION ALL SELECT '031_demand_forecast', COUNT(*) > 0 FROM information_schema.TABLES
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'departure_forecasts'
UNION ALL SELECT '032_tour_deposit', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'bookings' AND COLUMN_NAME = 'payment_plan'
UNION ALL SELECT '033_fare_classes', COUNT(*) > 0 FROM information_schema.TABLES
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'departure_fare_classes'
UNION ALL SELECT '034_unconstrained_demand', COUNT(*) > 0 FROM information_schema.COLUMNS
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'departure_forecasts' AND COLUMN_NAME = 'demand'
UNION ALL SELECT '035_service_request_messages', COUNT(*) > 0 FROM information_schema.TABLES
  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'service_request_messages';
