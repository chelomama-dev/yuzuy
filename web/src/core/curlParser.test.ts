import { parseCurlCommand } from './curlParser';

describe('parseCurlCommand', () => {
  it('parses POST with headers, multiline continuations, and JSON body', () => {
    const cmd = `curl -X POST https://api.example.dev/v1/orders \\
      -H "Authorization: Bearer tok_123" \\
      -H 'Content-Type: application/json' \\
      --data-raw '{"item":"yuzu","qty":2}'`;

    const parsed = parseCurlCommand(cmd);

    expect(parsed.method).toBe('POST');
    expect(parsed.url).toBe('https://api.example.dev/v1/orders');
    expect(parsed.headers).toEqual([
      { key: 'Authorization', value: 'Bearer tok_123' },
      { key: 'Content-Type', value: 'application/json' },
    ]);
    expect(parsed.body).toBe('{"item":"yuzu","qty":2}');
  });

  it('infers POST when data is provided without -X', () => {
    const parsed = parseCurlCommand(`curl https://api.example.dev/hook -d '{"ok":true}'`);
    expect(parsed.method).toBe('POST');
    expect(parsed.body).toBe('{"ok":true}');
  });

  it('throws when no URL is present', () => {
    expect(() => parseCurlCommand('curl -H "Accept: application/json"')).toThrow(/URL/);
  });
});
