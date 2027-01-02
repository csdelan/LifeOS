-- 0082__day_objectives.sql
-- TODAY-1, D6: the one to three Tasks Chris picks as today's objectives.
--
--   * Picking or dropping one writes a `note` event (declared) with the whole day's choice:
--       day_objectives  {day, tasks}
--     day is a home-zone day (yyyy-MM-dd) and tasks the Tasks' ids, in the order he picked them.
--     The newest per day wins, by recorded_at (then id).
--   * A new day starts with none, so nothing runs overnight to clear them, and the Tasks
--     themselves are never written: the event has no edge to them.
--
-- bsk.event_record names a choice by its day, so the change feed shows only its newest version,
-- and event_record_idx, whose contents the function decides, is rebuilt (AGENTS.md).

CREATE INDEX event_day_objectives_idx ON bsk.event ((payload->'day_objectives'->>'day'), recorded_at)
    WHERE kind = 'note' AND jsonb_exists(payload, 'day_objectives');

CREATE VIEW bsk.v_day_objectives AS
WITH version AS (
    SELECT e.id AS event_id,
           e.payload->'day_objectives'->>'day' AS day_key,
           e.payload->'day_objectives'->'tasks' AS tasks,
           e.recorded_at,
           row_number() OVER (PARTITION BY e.payload->'day_objectives'->>'day' ORDER BY e.recorded_at DESC, e.id DESC) AS rn
    FROM bsk.event e
    WHERE e.kind = 'note'
      AND jsonb_exists(e.payload, 'day_objectives')
      AND jsonb_typeof(e.payload->'day_objectives') = 'object'
)
SELECT day_key,
       CASE WHEN jsonb_typeof(tasks) = 'array' THEN tasks ELSE '[]'::jsonb END AS tasks,
       recorded_at AS chosen_at,
       event_id
FROM version
WHERE rn = 1
  AND day_key IS NOT NULL;

COMMENT ON VIEW bsk.v_day_objectives IS
    'TODAY-1, D6: the Tasks Chris picked as a day''s objectives, one row per day he picked any: the newest day_objectives event by recorded_at. day_key is the home-zone day (yyyy-MM-dd); tasks a JSON array of Task ids in the order he picked them.';

GRANT SELECT ON bsk.v_day_objectives TO bsk_reader;

CREATE OR REPLACE FUNCTION bsk.event_record(source_id text, external_id text, payload jsonb)
RETURNS text
LANGUAGE sql IMMUTABLE PARALLEL SAFE
AS $$
    SELECT CASE
        WHEN source_id = 'oura' AND external_id IS NOT NULL
            THEN 'oura:' || regexp_replace(external_id, ':[^:]*:[^:]*$', '')
        WHEN payload->'meal'->>'id' IS NOT NULL THEN 'meal:' || (payload->'meal'->>'id')
        WHEN payload->'fast'->>'id' IS NOT NULL THEN 'fast:' || (payload->'fast'->>'id')
        WHEN payload->'space_photo'->>'id' IS NOT NULL THEN 'space_photo:' || (payload->'space_photo'->>'id')
        WHEN payload->'space_rating'->>'id' IS NOT NULL THEN 'space_rating:' || (payload->'space_rating'->>'id')
        WHEN payload->'metric_reading'->>'id' IS NOT NULL THEN 'metric_reading:' || (payload->'metric_reading'->>'id')
        WHEN payload->'lab_visit'->>'id' IS NOT NULL THEN 'lab_visit:' || (payload->'lab_visit'->>'id')
        WHEN payload->'exception_day'->>'day' IS NOT NULL THEN 'exception_day:' || (payload->'exception_day'->>'day')
        WHEN payload->'workout_note'->>'workout' IS NOT NULL THEN 'workout_note:' || (payload->'workout_note'->>'workout')
        WHEN payload->'focus'->>'level' IS NOT NULL THEN 'focus:' || (payload->'focus'->>'level')
        WHEN payload->'done'->>'id' IS NOT NULL THEN 'done:' || (payload->'done'->>'id')
        WHEN payload->'day_objectives'->>'day' IS NOT NULL THEN 'day_objectives:' || (payload->'day_objectives'->>'day')
    END;
$$;

COMMENT ON FUNCTION bsk.event_record(text, text, jsonb) IS
    'The record an event is a version of (an Oura record, a meal, a fast, a space photo or rating, a metric reading, a lab visit, an exception day, a workout''s note, the Primary focus, a correction of something logged as done, a day''s objectives), or null when it stands alone. Its newest version by recorded_at is the record.';

REINDEX INDEX bsk.event_record_idx;
