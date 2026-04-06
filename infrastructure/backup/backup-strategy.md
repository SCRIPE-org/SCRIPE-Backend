# NEXORA Backup & Disaster Recovery Strategy

> Enterprise-grade backup procedures for SQL Server, Oracle, and PostgreSQL deployments.

---

## Backup Schedule (RPO/RTO Targets)

| Tier | RPO | RTO | Schedule | Retention |
|---|---|---|---|---|
| **Full** | 24h | 4h | Daily 2:00 AM UTC | 30 days |
| **Differential** | 6h | 2h | Every 6 hours | 7 days |
| **Transaction Log** | 15 min | 30 min | Every 15 minutes | 3 days |

> **RPO** = Recovery Point Objective (max data loss tolerable)
> **RTO** = Recovery Time Objective (max downtime tolerable)

---

## SQL Server

### Full Backup
```sql
BACKUP DATABASE [Nexora_Identity]
TO DISK = N'/backups/nexora_identity_full_YYYYMMDD.bak'
WITH COMPRESSION, CHECKSUM, INIT,
     NAME = N'Nexora Identity - Full Backup',
     STATS = 10;

BACKUP DATABASE [Nexora_Entitlements]
TO DISK = N'/backups/nexora_entitlements_full_YYYYMMDD.bak'
WITH COMPRESSION, CHECKSUM, INIT;
```

### Transaction Log Backup
```sql
BACKUP LOG [Nexora_Identity]
TO DISK = N'/backups/nexora_identity_log_YYYYMMDD_HHMMSS.trn'
WITH COMPRESSION, CHECKSUM;
```

### Automated SQL Agent Job
```sql
-- Create a maintenance plan or use:
EXEC sp_add_schedule @schedule_name = N'NexoraFullBackup',
    @freq_type = 4, @freq_interval = 1,
    @active_start_time = 020000; -- 2:00 AM
```

---

## Oracle

### RMAN Full Backup
```bash
rman target / <<EOF
CONFIGURE RETENTION POLICY TO RECOVERY WINDOW OF 30 DAYS;
CONFIGURE CONTROLFILE AUTOBACKUP ON;

RUN {
  ALLOCATE CHANNEL c1 DEVICE TYPE DISK FORMAT '/backups/nexora_%U';
  BACKUP AS COMPRESSED BACKUPSET DATABASE PLUS ARCHIVELOG;
  DELETE NOPROMPT OBSOLETE;
}
EOF
```

### Oracle Data Pump (Logical)
```bash
expdp NEXORA_IDENTITY/nexora@XEPDB1 \
  directory=BACKUP_DIR \
  dumpfile=nexora_identity_%U.dmp \
  logfile=nexora_identity_export.log \
  schemas=NEXORA_IDENTITY \
  compression=ALL
```

---

## PostgreSQL

### pg_dump (Logical)
```bash
pg_dump -Fc -Z 9 -j 4 \
  -h localhost -U nexora_identity -d nexora_identity \
  -f /backups/nexora_identity_$(date +%Y%m%d).dump
```

### pg_basebackup (Physical — for PITR)
```bash
pg_basebackup -h localhost -U nexora_replication \
  -D /backups/base/$(date +%Y%m%d) \
  --wal-method=stream --checkpoint=fast --compress=gzip
```

### WAL Archiving (Point-in-Time Recovery)
```
# postgresql.conf
archive_mode = on
archive_command = 'cp %p /backups/wal/%f'
```

---

## Redis Backup

```bash
# Trigger RDB snapshot
redis-cli -h localhost BGSAVE

# Copy RDB file
cp /var/lib/redis/dump.rdb /backups/redis/dump_$(date +%Y%m%d).rdb
```

---

## File Storage Backup

```bash
# Sync FileHost directory to backup location
rsync -avz --delete \
  /app/FileHost/ \
  /backups/filehost/$(date +%Y%m%d)/

# Or for cloud storage:
aws s3 sync s3://nexora-uploads s3://nexora-backups/uploads/$(date +%Y%m%d)
```

---

## Verification Checklist

After every backup:

- [ ] Verify backup file exists and has reasonable size
- [ ] Run `RESTORE VERIFYONLY` (SQL Server) or `pg_restore --list` (PostgreSQL)
- [ ] Test restore to a staging environment (monthly)
- [ ] Verify application starts against restored database
- [ ] Check seed data integrity (roles, permissions exist)
- [ ] Run health check endpoint: `curl /health/startup`
- [ ] Document any anomalies in the backup log

---

## Disaster Recovery Runbook

### 1. Assess the Situation
- What failed? (DB, storage, full server)
- What's the latest clean backup?
- Are transaction logs available?

### 2. Restore Database
```sql
-- SQL Server
RESTORE DATABASE [Nexora_Identity]
FROM DISK = N'/backups/nexora_identity_full_20260406.bak'
WITH REPLACE, RECOVERY;

-- Apply transaction logs for point-in-time recovery
RESTORE LOG [Nexora_Identity]
FROM DISK = N'/backups/nexora_identity_log_20260406_143000.trn'
WITH NORECOVERY;

RESTORE DATABASE [Nexora_Identity] WITH RECOVERY;
```

### 3. Verify Recovery
```bash
# Start the application
dotnet run

# Check health
curl http://localhost:5001/health/startup
curl http://localhost:5001/health/ready

# Verify data integrity
curl -H "Authorization: Bearer $TOKEN" http://localhost:5001/api/roles
```

### 4. Post-Recovery
- [ ] Verify all modules report healthy
- [ ] Check audit logs for the gap period
- [ ] Notify affected tenants if data loss occurred
- [ ] Update backup schedule if needed
- [ ] Conduct post-mortem within 48 hours
