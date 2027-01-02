-- 0081__done_corrections.sql
-- CAP-7: correcting or removing something logged as done.
--
--   * The log is append-only, so the entry's own event never changes. A correction is a new
--     `activity` event (declared) that says which entry it's of:
--       done  {id}          with the new `text`, at the new day, and its own `concerns` edges
--       done  {id, voided}  with no text: the entry is removed
--     id is the event the entry was first logged as, which stays the entry's id.
--   * The NEWEST correction WINS, by recorded_at (then id), and any correction wins over the
--     entry's first event.
--
-- bsk.event_record names the corrections of an entry, so a read finds the newest by
-- event_record_idx, which is rebuilt, as the function decides what it holds (AGENTS.md). An entry's
-- first event isn't named by it (it has no payload key of its own, and a function over the payload
-- can't see its id), so the reads that fold entries name it themselves (DoneReader, ChangeReader).

-- NOT VALID, as 0062's checks: no event written before this has the key.
ALTER TABLE bsk.event ADD CONSTRAINT event_done_id_check
    CHECK (NOT jsonb_exists(payload, 'done') OR coalesce(bsk.is_uuid_text(payload->'done'->>'id'), false))
    NOT VALID;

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
    END;
$$;

COMMENT ON FUNCTION bsk.event_record(text, text, jsonb) IS
    'The record an event is a version of (an Oura record, a meal, a fast, a space photo or rating, a metric reading, a lab visit, an exception day, a workout''s note, the Primary focus, a correction of something logged as done), or null when it stands alone. Its newest version by recorded_at is the record.';

REINDEX INDEX bsk.event_record_idx;
