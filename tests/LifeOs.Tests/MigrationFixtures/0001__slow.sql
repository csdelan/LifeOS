-- A migration that takes longer than a one-second command timeout (MigrationRunnerTests, CR178).
SELECT pg_sleep(1.5);
