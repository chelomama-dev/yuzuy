/// Pure Dart parser for pasted `curl` commands (POSIX shell quoting).
library;

import 'dart:convert';

/// Why a command could not be parsed.
enum CurlParseError {
  empty,
  notCurl,
  missingUrl,
  missingValue,
  unterminatedQuote,
}

/// Parts of the command that were understood but could not be imported.
enum CurlWarning {
  fileReference,
  multipartUnsupported,
  insecureIgnored,
  unsupportedOption,
}

class CurlParseException implements Exception {
  const CurlParseException(this.error);

  final CurlParseError error;

  @override
  String toString() => 'CurlParseException(${error.name})';
}

class CurlRequest {
  const CurlRequest({
    required this.method,
    required this.url,
    required this.headers,
    required this.body,
    required this.warnings,
  });

  final String method;
  final String url;
  final Map<String, String> headers;
  final String? body;
  final Set<CurlWarning> warnings;
}

class CurlParser {
  const CurlParser();

  CurlRequest parse(String command) {
    final tokens = _tokenize(command);
    if (tokens.isNotEmpty && tokens.first == r'$') tokens.removeAt(0);
    if (tokens.isEmpty) throw const CurlParseException(CurlParseError.empty);

    final program = tokens.first.split('/').last.toLowerCase();
    if (program != 'curl' && program != 'curl.exe') {
      throw const CurlParseException(CurlParseError.notCurl);
    }

    return _CommandReader(tokens.sublist(1)).read();
  }

  static List<String> _tokenize(String input) {
    final source = input.replaceAll('\r\n', '\n');
    final tokens = <String>[];
    final current = StringBuffer();
    var hasToken = false;
    var i = 0;

    void flush() {
      if (hasToken) tokens.add(current.toString());
      current.clear();
      hasToken = false;
    }

    String charAt(int index) => index < source.length ? source[index] : '';

    while (i < source.length) {
      final char = source[i];

      if (char == r'\') {
        final next = charAt(i + 1);
        // A backslash before a newline only joins lines.
        if (next != '\n' && next.isNotEmpty) {
          current.write(next);
          hasToken = true;
        }
        i += 2;
      } else if (char == "'") {
        final end = source.indexOf("'", i + 1);
        if (end < 0) {
          throw const CurlParseException(CurlParseError.unterminatedQuote);
        }
        current.write(source.substring(i + 1, end));
        hasToken = true;
        i = end + 1;
      } else if (char == r'$' && charAt(i + 1) == "'") {
        i = _readAnsiC(source, i + 2, current);
        hasToken = true;
      } else if (char == '"') {
        i = _readDoubleQuoted(source, i + 1, current);
        hasToken = true;
      } else if (char == ' ' || char == '\t' || char == '\n') {
        flush();
        i++;
      } else if (char == '|' ||
          char == ';' ||
          char == '>' ||
          char == '<' ||
          (char == '&' && (charAt(i + 1) == '&' || !hasToken))) {
        // Shell operators end the curl command. Drop a file descriptor ("2>").
        if (RegExp(r'^\d+$').hasMatch(current.toString())) hasToken = false;
        break;
      } else {
        current.write(char);
        hasToken = true;
        i++;
      }
    }

    flush();
    return tokens;
  }

  static int _readDoubleQuoted(String source, int start, StringBuffer out) {
    var i = start;
    while (i < source.length) {
      final char = source[i];
      if (char == '"') return i + 1;
      if (char == r'\' && i + 1 < source.length) {
        final next = source[i + 1];
        if (next == '"' || next == r'\' || next == r'$' || next == '`') {
          out.write(next);
          i += 2;
          continue;
        }
        if (next == '\n') {
          i += 2;
          continue;
        }
      }
      out.write(char);
      i++;
    }
    throw const CurlParseException(CurlParseError.unterminatedQuote);
  }

  /// Reads bash `$'...'` strings, which browsers use for bodies with newlines.
  static int _readAnsiC(String source, int start, StringBuffer out) {
    const simple = {
      'n': '\n',
      't': '\t',
      'r': '\r',
      r'\': r'\',
      "'": "'",
      '"': '"',
    };
    const hexLengths = {'x': 2, 'u': 4, 'U': 8};
    final hexDigit = RegExp('[0-9a-fA-F]');

    var i = start;
    while (i < source.length) {
      final char = source[i];
      if (char == "'") return i + 1;
      if (char != r'\' || i + 1 >= source.length) {
        out.write(char);
        i++;
        continue;
      }

      final next = source[i + 1];
      i += 2;
      final replacement = simple[next];
      if (replacement != null) {
        out.write(replacement);
        continue;
      }

      final maxDigits = hexLengths[next];
      if (maxDigits != null) {
        var end = i;
        while (end < source.length &&
            end - i < maxDigits &&
            hexDigit.hasMatch(source[end])) {
          end++;
        }
        if (end > i) {
          final code = int.parse(source.substring(i, end), radix: 16);
          if (code <= 0x10FFFF) {
            out.writeCharCode(code);
            i = end;
            continue;
          }
        }
      }

      out.write('\\$next');
    }
    throw const CurlParseException(CurlParseError.unterminatedQuote);
  }
}

/// Walks the arguments that follow `curl`.
class _CommandReader {
  _CommandReader(this._args);

  static const _shortWithValue = {
    'X', 'H', 'd', 'u', 'A', 'e', 'b', 'F', 'o', 'm', 'w', //
    'x', 'T', 'E', 'c', 'D', 'K', 'r', 'U',
  };

  static const _shortFlags = {
    's', 'S', 'L', 'v', 'i', 'I', 'k', 'G', 'f', 'g', //
    'N', '#', 'O', 'J', 'n', '4', '6',
  };

  static const _longWithValue = {
    '--request', '--header', '--data', '--data-raw', '--data-binary', //
    '--data-ascii', '--data-urlencode', '--json', '--user', '--user-agent',
    '--referer', '--cookie', '--url', '--form', '--form-string', '--output',
    '--max-time', '--connect-timeout', '--write-out', '--proxy',
    '--upload-file', '--cert', '--key', '--cacert', '--cookie-jar',
    '--dump-header', '--config', '--range', '--proxy-user', '--retry',
    '--retry-delay', '--max-redirs', '--resolve', '--connect-to',
  };

  static const _longFlags = {
    '--silent', '--show-error', '--location', '--verbose', '--include', //
    '--head', '--insecure', '--get', '--fail', '--fail-with-body',
    '--compressed', '--globoff', '--no-buffer', '--progress-bar',
    '--http1.0', '--http1.1', '--http2', '--http3', '--tlsv1.2', '--tlsv1.3',
    '--ipv4', '--ipv6', '--no-progress-meter', '--location-trusted',
  };

  final List<String> _args;
  final _headers = <String, String>{};
  final _data = <String>[];
  final _warnings = <CurlWarning>{};
  var _index = 0;
  var _isJson = false;
  var _isHead = false;
  var _isGet = false;
  String? _method;
  String? _url;

  CurlRequest read() {
    while (_index < _args.length) {
      final arg = _args[_index++];
      if (arg.length > 2 && arg.startsWith('--')) {
        _readLong(arg);
      } else if (arg.length > 1 && arg.startsWith('-') && arg != '--') {
        _readShortCluster(arg.substring(1));
      } else if (arg != '--' && arg.isNotEmpty) {
        _url ??= arg;
      }
    }
    return _build();
  }

  String _nextValue() {
    if (_index >= _args.length) {
      throw const CurlParseException(CurlParseError.missingValue);
    }
    return _args[_index++];
  }

  void _readLong(String option) {
    if (_longWithValue.contains(option)) {
      _apply(option, _nextValue());
    } else if (_longFlags.contains(option)) {
      _applyFlag(option);
    } else {
      _warnings.add(CurlWarning.unsupportedOption);
    }
  }

  /// Handles `-sSL`, `-XPOST` and `-H'Name: value'`.
  void _readShortCluster(String cluster) {
    for (var i = 0; i < cluster.length; i++) {
      final letter = cluster[i];
      if (_shortWithValue.contains(letter)) {
        final attached = cluster.substring(i + 1);
        _apply('-$letter', attached.isEmpty ? _nextValue() : attached);
        return;
      }
      if (_shortFlags.contains(letter)) {
        _applyFlag('-$letter');
      } else {
        _warnings.add(CurlWarning.unsupportedOption);
      }
    }
  }

  void _applyFlag(String flag) {
    switch (flag) {
      case '-I' || '--head':
        _isHead = true;
      case '-G' || '--get':
        _isGet = true;
      case '-k' || '--insecure':
        _warnings.add(CurlWarning.insecureIgnored);
    }
  }

  void _apply(String option, String value) {
    switch (option) {
      case '-X' || '--request':
        _method = value.toUpperCase();
      case '--url':
        _url ??= value;
      case '-H' || '--header':
        _addHeaderLine(value);
      case '-d' || '--data' || '--data-ascii' || '--data-binary':
        if (value.startsWith('@')) {
          _warnings.add(CurlWarning.fileReference);
        } else {
          _data.add(value);
        }
      case '--data-raw':
        _data.add(value);
      case '--data-urlencode':
        _addUrlEncoded(value);
      case '--json':
        _isJson = true;
        if (value.startsWith('@')) {
          _warnings.add(CurlWarning.fileReference);
        } else {
          _data.add(value);
        }
      case '-u' || '--user':
        final pair = value.contains(':') ? value : '$value:';
        _setHeader('Authorization', 'Basic ${base64Encode(utf8.encode(pair))}');
      case '-A' || '--user-agent':
        _setHeader('User-Agent', value);
      case '-e' || '--referer':
        _setHeader('Referer', value);
      case '-b' || '--cookie':
        if (value.contains('=')) {
          _appendHeader('Cookie', value, '; ');
        } else {
          _warnings.add(CurlWarning.fileReference);
        }
      case '-F' || '--form' || '--form-string' || '-T' || '--upload-file':
        _warnings.add(CurlWarning.multipartUnsupported);
    }
  }

  void _addHeaderLine(String line) {
    if (line.startsWith('@')) {
      _warnings.add(CurlWarning.fileReference);
      return;
    }
    final colon = line.indexOf(':');
    if (colon > 0) {
      final value = line.substring(colon + 1).trim();
      // curl treats "Name:" as "do not send this header".
      if (value.isNotEmpty) {
        _appendHeader(line.substring(0, colon).trim(), value, ', ');
      }
    } else if (line.endsWith(';') && line.length > 1) {
      _setHeader(line.substring(0, line.length - 1).trim(), '');
    }
  }

  void _addUrlEncoded(String value) {
    final equals = value.indexOf('=');
    final at = value.indexOf('@');
    if (at >= 0 && (equals < 0 || at < equals)) {
      _warnings.add(CurlWarning.fileReference);
    } else if (equals < 0) {
      _data.add(Uri.encodeQueryComponent(value));
    } else {
      final name = value.substring(0, equals);
      final content = Uri.encodeQueryComponent(value.substring(equals + 1));
      _data.add(name.isEmpty ? content : '$name=$content');
    }
  }

  String? _existingHeader(String name) {
    final lower = name.toLowerCase();
    for (final key in _headers.keys) {
      if (key.toLowerCase() == lower) return key;
    }
    return null;
  }

  void _setHeader(String name, String value) {
    _headers[_existingHeader(name) ?? name] = value;
  }

  void _appendHeader(String name, String value, String separator) {
    final key = _existingHeader(name);
    if (key == null) {
      _headers[name] = value;
    } else {
      _headers[key] = '${_headers[key]}$separator$value';
    }
  }

  CurlRequest _build() {
    var url = _url;
    if (url == null) {
      throw const CurlParseException(CurlParseError.missingUrl);
    }
    if (!url.contains('://')) url = 'http://$url';

    var body = _data.isEmpty ? null : _data.join(_isJson ? '' : '&');
    if (_isGet && body != null) {
      url = '$url${url.contains('?') ? '&' : '?'}$body';
      body = null;
    }

    if (body != null && _existingHeader('Content-Type') == null) {
      _headers['Content-Type'] = _isJson
          ? 'application/json'
          : 'application/x-www-form-urlencoded';
    }
    if (_isJson && _existingHeader('Accept') == null) {
      _headers['Accept'] = 'application/json';
    }

    final method =
        _method ??
        (_isHead
            ? 'HEAD'
            : body != null
            ? 'POST'
            : 'GET');

    return CurlRequest(
      method: method,
      url: url,
      headers: Map.unmodifiable(_headers),
      body: body,
      warnings: Set.unmodifiable(_warnings),
    );
  }
}
