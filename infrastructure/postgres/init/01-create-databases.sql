-- One PostgreSQL instance with database-per-service for local development.
-- Production uses separate roles and, for critical contexts, separate clusters.

SELECT 'CREATE DATABASE keycloak' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'keycloak')\gexec
SELECT 'CREATE DATABASE account_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'account_db')\gexec
SELECT 'CREATE DATABASE creator_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'creator_db')\gexec
SELECT 'CREATE DATABASE content_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'content_db')\gexec
SELECT 'CREATE DATABASE media_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'media_db')\gexec
SELECT 'CREATE DATABASE membership_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'membership_db')\gexec
SELECT 'CREATE DATABASE billing_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'billing_db')\gexec
SELECT 'CREATE DATABASE ledger_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'ledger_db')\gexec
SELECT 'CREATE DATABASE engagement_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'engagement_db')\gexec
SELECT 'CREATE DATABASE trust_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'trust_db')\gexec
SELECT 'CREATE DATABASE analytics_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'analytics_db')\gexec
SELECT 'CREATE DATABASE integration_db' WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'integration_db')\gexec
