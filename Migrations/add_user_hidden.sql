-- Add user_hidden column for soft-delete support on support tickets
-- Run this SQL once against your vmgamingsystem database

ALTER TABLE supportticket 
ADD COLUMN IF NOT EXISTS user_hidden TINYINT(1) DEFAULT 0;
