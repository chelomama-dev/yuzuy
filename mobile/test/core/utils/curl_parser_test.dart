import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/utils/curl_parser.dart';

void main() {
  const parser = CurlParser();

  Matcher throwsCurlError(CurlParseError error) => throwsA(
    isA<CurlParseException>().having((e) => e.error, 'error', error),
  );

  group('method and URL', () {
    test('defaults to GET', () {
      final result = parser.parse('curl https://api.example.com/health');

      expect(result.method, 'GET');
      expect(result.url, 'https://api.example.com/health');
      expect(result.headers, isEmpty);
      expect(result.body, isNull);
      expect(result.warnings, isEmpty);
    });

    test('reads -X, --request, attached -XPUT and --url', () {
      expect(parser.parse('curl -X delete https://a.dev/1').method, 'DELETE');
      expect(
        parser.parse('curl --request PATCH https://a.dev').method,
        'PATCH',
      );
      expect(parser.parse('curl -XPUT https://a.dev').method, 'PUT');
      expect(
        parser.parse('curl --url https://a.dev/x').url,
        'https://a.dev/x',
      );
    });

    test('-I and --head produce HEAD', () {
      expect(parser.parse('curl -I https://a.dev').method, 'HEAD');
      expect(parser.parse('curl --head https://a.dev').method, 'HEAD');
    });

    test('adds http:// to a URL without scheme, as curl does', () {
      expect(parser.parse('curl example.com/ping').url, 'http://example.com/ping');
    });

    test('accepts a leading shell prompt and surrounding whitespace', () {
      expect(parser.parse('  \$ curl https://a.dev \n').url, 'https://a.dev');
    });

    test('keeps a query string with ampersands', () {
      expect(
        parser.parse("curl 'https://a.dev/s?q=1&p=2'").url,
        'https://a.dev/s?q=1&p=2',
      );
    });
  });

  group('headers', () {
    test('reads -H and --header, trimming values', () {
      final result = parser.parse(
        'curl -H "Accept: application/json" '
        "--header 'X-Trace:  abc:def ' https://a.dev",
      );

      expect(result.headers, {
        'Accept': 'application/json',
        'X-Trace': 'abc:def',
      });
    });

    test('reads attached -H value', () {
      final result = parser.parse("curl -H'Accept: */*' https://a.dev");

      expect(result.headers, {'Accept': '*/*'});
    });

    test('"Name;" sends an empty header and "Name:" removes it', () {
      final result = parser.parse(
        "curl -H 'X-Empty;' -H 'Accept:' https://a.dev",
      );

      expect(result.headers, {'X-Empty': ''});
    });

    test('-u becomes a Basic Authorization header', () {
      final result = parser.parse('curl -u ada:s3cret https://a.dev');

      expect(
        result.headers['Authorization'],
        'Basic ${base64Encode(utf8.encode('ada:s3cret'))}',
      );
    });

    test('-A, -e and -b map to their headers', () {
      final result = parser.parse(
        "curl -A 'agent/1' -e https://ref.dev -b 'a=1; b=2' https://a.dev",
      );

      expect(result.headers, {
        'User-Agent': 'agent/1',
        'Referer': 'https://ref.dev',
        'Cookie': 'a=1; b=2',
      });
    });
  });

  group('body', () {
    test('data implies POST and a form content type', () {
      final result = parser.parse("curl -d 'a=1' -d 'b=2' https://a.dev");

      expect(result.method, 'POST');
      expect(result.body, 'a=1&b=2');
      expect(
        result.headers['Content-Type'],
        'application/x-www-form-urlencoded',
      );
    });

    test('keeps an explicit content type, whatever its casing', () {
      final result = parser.parse(
        "curl -H 'content-type: application/json' "
        '--data-raw \'{"a":"b c"}\' https://a.dev',
      );

      expect(result.headers, {'content-type': 'application/json'});
      expect(result.body, '{"a":"b c"}');
    });

    test('--json sets content type and accept', () {
      final result = parser.parse("curl --json '{\"n\":1}' https://a.dev");

      expect(result.method, 'POST');
      expect(result.body, '{"n":1}');
      expect(result.headers, {
        'Content-Type': 'application/json',
        'Accept': 'application/json',
      });
    });

    test('--data-urlencode encodes the value only', () {
      final result = parser.parse(
        "curl --data-urlencode 'q=a b&c' https://a.dev",
      );

      expect(result.body, 'q=a+b%26c');
    });

    test('-G moves data to the query string', () {
      final result = parser.parse(
        'curl -G -d a=1 -d b=2 https://a.dev/s?x=0',
      );

      expect(result.method, 'GET');
      expect(result.url, 'https://a.dev/s?x=0&a=1&b=2');
      expect(result.body, isNull);
      expect(result.headers, isEmpty);
    });

    test('an explicit method wins over the data default', () {
      expect(parser.parse('curl -X PUT -d a=1 https://a.dev').method, 'PUT');
    });

    test('warns instead of reading @file references', () {
      final result = parser.parse('curl -d @payload.json https://a.dev');

      expect(result.body, isNull);
      expect(result.warnings, contains(CurlWarning.fileReference));
    });

    test('--data-raw keeps a leading @ literally', () {
      final result = parser.parse("curl --data-raw '@me' https://a.dev");

      expect(result.body, '@me');
      expect(result.warnings, isEmpty);
    });

    test('warns about multipart forms', () {
      final result = parser.parse('curl -F file=@a.png https://a.dev');

      expect(result.url, 'https://a.dev');
      expect(result.warnings, contains(CurlWarning.multipartUnsupported));
    });
  });

  group('shell syntax', () {
    test('joins backslash line continuations (browser "Copy as cURL")', () {
      final result = parser.parse('''
curl 'https://api.example.com/v1/orders' \\
  -H 'accept: application/json' \\
  -H 'authorization: Bearer abc.def' \\
  --data-raw '{"id":1}' \\
  --compressed
''');

      expect(result.url, 'https://api.example.com/v1/orders');
      expect(result.method, 'POST');
      expect(result.headers['authorization'], 'Bearer abc.def');
      expect(result.body, '{"id":1}');
      expect(result.warnings, isEmpty);
    });

    test('handles escapes inside double quotes', () {
      final result = parser.parse(
        'curl -d "{\\"name\\":\\"yu\\\\zu\\"}" https://a.dev',
      );

      expect(result.body, '{"name":"yu\\zu"}');
    });

    test('concatenates adjacent quoted segments', () {
      final result = parser.parse(
        "curl -d 'it'\\''s' https://a.dev",
      );

      expect(result.body, "it's");
    });

    test(r"decodes ANSI-C $'...' strings", () {
      final result = parser.parse(
        r"curl --data-raw $'line1\nline2\t\'q\' é' https://a.dev",
      );

      expect(result.body, "line1\nline2\t'q' é");
    });

    test('preserves newlines inside quoted bodies', () {
      final result = parser.parse("curl -d '{\n  \"a\": 1\n}' https://a.dev");

      expect(result.body, '{\n  "a": 1\n}');
    });

    test('stops at shell operators', () {
      final result = parser.parse(
        'curl https://a.dev/h | jq . && echo https://b.dev',
      );

      expect(result.url, 'https://a.dev/h');
    });
  });

  group('options', () {
    test('ignores common flags, including combined short flags', () {
      final result = parser.parse(
        'curl -sSL -v --location --compressed https://a.dev',
      );

      expect(result.url, 'https://a.dev');
      expect(result.warnings, isEmpty);
    });

    test('skips the argument of options that take one', () {
      final result = parser.parse(
        'curl -o out.txt --max-time 5 -w "%{http_code}" https://a.dev',
      );

      expect(result.url, 'https://a.dev');
    });

    test('handles a value attached to combined flags', () {
      expect(parser.parse('curl -sXPOST https://a.dev').method, 'POST');
    });

    test('warns that -k is not applied', () {
      expect(
        parser.parse('curl -k https://a.dev').warnings,
        contains(CurlWarning.insecureIgnored),
      );
    });

    test('warns about unknown options', () {
      expect(
        parser.parse('curl --nope https://a.dev').warnings,
        contains(CurlWarning.unsupportedOption),
      );
    });
  });

  group('errors', () {
    test('rejects empty input', () {
      expect(() => parser.parse('   '), throwsCurlError(CurlParseError.empty));
    });

    test('rejects text that is not a curl command', () {
      expect(
        () => parser.parse('wget https://a.dev'),
        throwsCurlError(CurlParseError.notCurl),
      );
    });

    test('rejects a command without URL', () {
      expect(
        () => parser.parse("curl -H 'A: 1'"),
        throwsCurlError(CurlParseError.missingUrl),
      );
    });

    test('rejects an unterminated quote', () {
      expect(
        () => parser.parse("curl 'https://a.dev"),
        throwsCurlError(CurlParseError.unterminatedQuote),
      );
    });

    test('rejects an option without its value', () {
      expect(
        () => parser.parse('curl https://a.dev -H'),
        throwsCurlError(CurlParseError.missingValue),
      );
    });
  });
}
