-- 0018: a room set to Maintenance / Offline (or deactivated) is no longer evaluated, so its open alerts
-- are resolved with this reason instead of staying open forever.

ALTER TABLE alerts
    MODIFY COLUMN resolution_reason ENUM('Manual','ConditionCleared','ForecastDidNotOccur','RoomNotOperational') NULL;
