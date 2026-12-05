CREATE TABLE instruments (
    id INTEGER GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    isin VARCHAR(12) NOT NULL UNIQUE
        CHECK (isin ~ '^[A-Z]{2}[A-Z0-9]{9}[0-9]$'),
    name VARCHAR(255) NOT NULL CHECK (length(trim(name)) > 0),
    instrument_type VARCHAR(50) NOT NULL,
    currency VARCHAR(3) NOT NULL CHECK (currency ~ '^[A-Z]{3}$'),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT clock_timestamp()
);

CREATE INDEX ix_instruments_updated_at_id
    ON instruments (updated_at, id);

CREATE FUNCTION set_instrument_updated_at()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at := clock_timestamp();
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_instruments_updated_at
BEFORE UPDATE ON instruments
FOR EACH ROW
EXECUTE FUNCTION set_instrument_updated_at();
