-- Two old days of made-up news for the tests, one of them with code in the text. Only ever put this in the local database.
INSERT OR REPLACE INTO news (day, stories, made_by, created) VALUES
  ('2001-01-01', '[{"headline":"A quiet first day","summary":"","links":[{"source":"Example","url":"https://example.com/a"}]}]', '', '2001-01-01T04:15:00.000Z'),
  ('2001-01-02', '[{"headline":"Lab <script>alert(1)</script> opens","summary":"A \"lab\" & <img src=x onerror=alert(1)> opened.","links":[{"source":"Example","url":"https://example.com/b"},{"source":"Other","url":"https://example.org/b"}]}]', 'test', '2001-01-02T04:15:00.000Z');
