CREATE TABLE IF NOT EXISTS ticks (
    id           BIGSERIAL PRIMARY KEY,
    source       TEXT          NOT NULL,
    ticker       TEXT          NOT NULL,
    price        NUMERIC(18,8) NOT NULL,
    volume       NUMERIC(18,8) NOT NULL,
    tick_time    TIMESTAMPTZ   NOT NULL,
    received_at  TIMESTAMPTZ   NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS ix_ticks_source_ticker_time
    ON ticks (source, ticker, tick_time DESC);
