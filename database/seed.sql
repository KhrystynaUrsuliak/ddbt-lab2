-- Safe to run repeatedly; existing rows and their timestamps are not changed.
INSERT INTO instruments (isin, name, instrument_type, currency)
VALUES
    ('US0378331005', 'Apple Inc.', 'EQUITY', 'USD'),
    ('US5949181045', 'Microsoft Corp.', 'EQUITY', 'USD'),
    ('NL0010273215', 'ASML Holding', 'EQUITY', 'EUR'),
    ('DE0007164600', 'SAP SE', 'EQUITY', 'EUR'),
    ('US0231351067', 'Amazon.com Inc.', 'EQUITY', 'USD')
ON CONFLICT (isin) DO NOTHING;
