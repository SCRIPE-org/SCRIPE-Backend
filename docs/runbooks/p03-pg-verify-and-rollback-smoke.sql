-- ============================================================================
-- SCRIPE P03 (SCRIPE-863) — PostgreSQL Verification & Smoke Check Script
-- Strictly READ-ONLY. Safe to execute against disposable PG18 rehearsal DBs
-- before and after `RenamePartyKernelToContacts` (20261226000100).
-- ============================================================================

-- 1. Verify exact 15 tables in schema "contacts" and 0 remaining in "partykernel"
SELECT table_schema, COUNT(*) AS table_count
FROM information_schema.tables
WHERE table_schema IN ('partykernel', 'contacts')
  AND table_type = 'BASE TABLE'
GROUP BY table_schema
ORDER BY table_schema;
-- Expected post-Up: contacts = 15, partykernel = (0 rows)

-- 2. Verify NO mixed-case "PartyLookupSearchTerms" remnant anywhere
SELECT table_schema, table_name
FROM information_schema.tables
WHERE table_name = 'PartyLookupSearchTerms';
-- Expected post-Up: 0 rows

-- 3. Verify exact PK (15), FK (12), Check Constraint (1), and Index (27, 10 unique) counts
SELECT
    (SELECT COUNT(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace
     WHERE n.nspname = 'contacts' AND c.contype = 'p') AS pk_count,
    (SELECT COUNT(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace
     WHERE n.nspname = 'contacts' AND c.contype = 'f') AS fk_count,
    (SELECT COUNT(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace
     WHERE n.nspname = 'contacts' AND c.contype = 'c') AS ck_count,
    (SELECT COUNT(*) FROM pg_indexes WHERE schemaname = 'contacts') AS ix_total_count,
    (SELECT COUNT(*) FROM pg_indexes WHERE schemaname = 'contacts' AND indexdef LIKE 'CREATE UNIQUE%') AS ix_unique_count;
-- Expected post-Up: pk=15, fk=12, ck=1, ix_total=27, ix_unique=10 (or 10 PK-backed + 10 unique secondary = verify 27 pg_indexes; note PKs appear in pg_indexes so total pg_indexes = 15+27=42!)
SELECT
    COUNT(*) FILTER (WHERE i.indisprimary) AS pk_indexes,
    COUNT(*) FILTER (WHERE NOT i.indisprimary) AS non_pk_indexes,
    COUNT(*) FILTER (WHERE NOT i.indisprimary AND i.indisunique) AS unique_non_pk_indexes
FROM pg_index i
JOIN pg_class tbl ON tbl.oid = i.indrelid
JOIN pg_namespace n ON n.oid = tbl.relnamespace
WHERE n.nspname = 'contacts';
-- Expected post-Up: pk_indexes=15, non_pk_indexes=27, unique_non_pk_indexes=10

-- 4. Verify RLS enabled + FORCE + 4 policies per table (15 * 4 = 60 policies)
SELECT
    c.relname AS table_name,
    c.relrowsecurity AS rls_enabled,
    c.relforcerowsecurity AS rls_forced,
    (SELECT COUNT(*) FROM pg_policies p WHERE p.schemaname = 'contacts' AND p.tablename = c.relname) AS policy_count
FROM pg_class c
JOIN pg_namespace n ON n.oid = c.relnamespace
WHERE n.nspname = 'contacts' AND c.relkind = 'r'
ORDER BY c.relname;
-- Expected post-apply: 15 rows, every row rls_enabled=true, rls_forced=true, policy_count=4

-- 5. Verify exact P01 + P02 preserved columns on contacts.contacts
SELECT column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'contacts' AND table_name = 'contacts'
  AND column_name IN ('linked_user_id', 'linked_customer_account_id', 'linked_admin_id')
ORDER BY column_name;
-- Expected post-Up: linked_customer_account_id (uuid, YES), linked_user_id (uuid, YES); linked_admin_id ABSENT

-- 6. Verify 63-byte truncated lookup index exists under canonical name
SELECT indexname
FROM pg_indexes
WHERE schemaname = 'contacts'
  AND indexname = 'IX_contact_lookup_search_terms_tenant_id_contact_type_profile_~';
-- Expected post-Up: 1 row

-- 7. Verify CHECK constraint name & definition preserved
SELECT conname, pg_get_constraintdef(oid) AS def
FROM pg_constraint c
JOIN pg_namespace n ON n.oid = c.connamespace
WHERE n.nspname = 'contacts' AND c.contype = 'c';
-- Expected post-Up: CK_contact_tenant_usages_used_nonnegative | CHECK ((used >= 0))

-- 8. Row-count & ID-digest baseline (run pre-Up against partykernel.* and post-Up against contacts.*)
SELECT 'contacts' AS tbl, COUNT(*) AS cnt, md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) AS id_md5 FROM contacts.contacts
UNION ALL SELECT 'person_profiles', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.person_profiles
UNION ALL SELECT 'organization_profiles', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.organization_profiles
UNION ALL SELECT 'contact_points', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.contact_points
UNION ALL SELECT 'contact_point_create_receipts', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.contact_point_create_receipts
UNION ALL SELECT 'person_profile_create_receipts', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.person_profile_create_receipts
UNION ALL SELECT 'organization_profile_create_receipts', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.organization_profile_create_receipts
UNION ALL SELECT 'contact_roles', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.contact_roles
UNION ALL SELECT 'contact_relationships', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.contact_relationships
UNION ALL SELECT 'merge_candidates', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.merge_candidates
UNION ALL SELECT 'contact_tenant_usages', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.contact_tenant_usages
UNION ALL SELECT 'idempotency_receipts', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.idempotency_receipts
UNION ALL SELECT 'outbox_messages', COUNT(*), md5(COALESCE(string_agg(id::text, ',' ORDER BY id), '')) FROM contacts.outbox_messages
UNION ALL SELECT 'inbox_messages', COUNT(*), md5(COALESCE(string_agg(event_id::text || ':' || handler_name, ',' ORDER BY event_id, handler_name), '')) FROM contacts.inbox_messages
UNION ALL SELECT 'contact_lookup_search_terms', COUNT(*), md5(COALESCE(string_agg(contact_id::text || ':' || field_key || ':' || profile_version::text || ':' || term, ',' ORDER BY contact_id, field_key, profile_version, term), '')) FROM contacts.contact_lookup_search_terms
ORDER BY tbl;

-- 9. Pre-cutover drain checks (must return 0 before running migration on production!)
SELECT
    (SELECT COUNT(*) FROM contacts.outbox_messages WHERE processed_on IS NULL) AS pending_outbox,
    (SELECT COUNT(*) FROM contacts.idempotency_receipts WHERE lease_expires_at_utc > NOW()) AS active_idemp_leases;

-- 10. Optional read-only Finance audit (verify 0 party.* values exist in finance.source_entity_type_key)
SELECT 'customer_invoices' AS tbl, COUNT(*) AS party_rows FROM finance.customer_invoices WHERE lower(btrim(source_entity_type_key)) LIKE 'party.%'
UNION ALL SELECT 'customer_invoice_lines', COUNT(*) FROM finance.customer_invoice_lines WHERE lower(btrim(source_entity_type_key)) LIKE 'party.%'
UNION ALL SELECT 'recorded_payments', COUNT(*) FROM finance.recorded_payments WHERE lower(btrim(source_entity_type_key)) LIKE 'party.%';
