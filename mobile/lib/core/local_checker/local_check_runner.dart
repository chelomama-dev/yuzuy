import 'dart:async';
import 'dart:convert';

import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/core/demo/demo_texts.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

final localCheckRunnerProvider = Provider<LocalCheckRunner>(
  (ref) => LocalCheckRunner(texts: () => ref.read(appLocalizationsProvider)),
);

@immutable
class LocalAssertionOutcome {
  const LocalAssertionOutcome({
    required this.assertion,
    required this.passed,
    required this.message,
    this.skipped = false,
  });

  final Assertion assertion;
  final bool passed;
  final bool skipped;
  final String message;
}

@immutable
class LocalCheckResult {
  const LocalCheckResult({
    required this.status,
    required this.httpStatusCode,
    required this.totalMs,
    required this.errorSummary,
    required this.assertions,
  });

  final MonitorStatus status;
  final int? httpStatusCode;
  final int totalMs;
  final String? errorSummary;
  final List<LocalAssertionOutcome> assertions;
}

/// Executes an HTTP check directly from the device and evaluates assertions
/// locally without contacting the Yuzuy backend.
class LocalCheckRunner {
  LocalCheckRunner({Dio? dio, this.texts = englishDemoTexts})
    : _dio =
          dio ??
          Dio(
            BaseOptions(
              responseType: ResponseType.plain,
              validateStatus: (_) => true,
            ),
          );

  final Dio _dio;

  /// The UI language of the messages.
  final DemoTexts texts;

  AppLocalizations get _l => texts();

  Future<LocalCheckResult> run(MonitorDetail monitor) async {
    final timeout = Duration(milliseconds: monitor.timeoutMs);
    final stopwatch = Stopwatch()..start();
    final cancelToken = CancelToken();
    var timedOut = false;
    final deadline = Timer(timeout, () {
      timedOut = true;
      cancelToken.cancel('timeout');
    });

    try {
      final response = await _dio.request<String>(
        monitor.url,
        cancelToken: cancelToken,
        options: Options(
          method: monitor.httpMethod,
          sendTimeout: timeout,
          receiveTimeout: timeout,
          responseType: ResponseType.plain,
          validateStatus: (_) => true,
        ),
      );
      stopwatch.stop();
      final totalMs = stopwatch.elapsedMilliseconds;
      final statusCode = response.statusCode;
      final body = response.data ?? '';
      final headers = _normalizeHeaders(response.headers.map);

      return evaluateResponse(
        assertions: monitor.assertions,
        statusCode: statusCode,
        totalMs: totalMs,
        headers: headers,
        body: body,
      );
    } on DioException catch (error) {
      stopwatch.stop();
      return LocalCheckResult(
        status: MonitorStatus.down,
        httpStatusCode: error.response?.statusCode,
        totalMs: stopwatch.elapsedMilliseconds,
        errorSummary: timedOut ? _l.localTimeout : _describeDioError(error),
        assertions: const [],
      );
    } finally {
      deadline.cancel();
    }
  }

  /// Evaluates [assertions] against an HTTP response.
  LocalCheckResult evaluateResponse({
    required List<Assertion> assertions,
    required int? statusCode,
    required int totalMs,
    required Map<String, String> headers,
    required String body,
  }) {
    final normalizedHeaders = {
      for (final entry in headers.entries) entry.key.toLowerCase(): entry.value,
    };

    Object? parsedJson;
    var jsonParsed = false;
    var jsonValid = false;
    Object? getJson() {
      if (!jsonParsed) {
        jsonParsed = true;
        try {
          parsedJson = jsonDecode(body);
          jsonValid = true;
        } on FormatException {
          jsonValid = false;
        }
      }
      return parsedJson;
    }

    final outcomes = <LocalAssertionOutcome>[
      for (final assertion in assertions)
        _evaluateOne(
          assertion,
          statusCode: statusCode,
          totalMs: totalMs,
          headers: normalizedHeaders,
          body: body,
          getJson: getJson,
          isJsonValid: () {
            getJson();
            return jsonValid;
          },
        ),
    ];

    LocalAssertionOutcome? firstDown;
    LocalAssertionOutcome? firstDegraded;
    for (final outcome in outcomes) {
      if (outcome.passed || outcome.skipped) continue;
      if (outcome.assertion.severity == AssertionSeverity.down) {
        firstDown ??= outcome;
      } else {
        firstDegraded ??= outcome;
      }
    }

    if (firstDown != null) {
      return LocalCheckResult(
        status: MonitorStatus.down,
        httpStatusCode: statusCode,
        totalMs: totalMs,
        errorSummary: firstDown.message,
        assertions: outcomes,
      );
    }
    if (firstDegraded != null) {
      return LocalCheckResult(
        status: MonitorStatus.degraded,
        httpStatusCode: statusCode,
        totalMs: totalMs,
        errorSummary: firstDegraded.message,
        assertions: outcomes,
      );
    }
    final hasStatusCodeAssertion = assertions.any(
      (assertion) => assertion.type == AssertionType.statusCode,
    );
    if (!hasStatusCodeAssertion &&
        (statusCode == null || statusCode < 200 || statusCode >= 400)) {
      return LocalCheckResult(
        status: MonitorStatus.down,
        httpStatusCode: statusCode,
        totalMs: totalMs,
        errorSummary: statusCode == null
            ? _l.localNoHttpCode
            : _l.localHttpCode(statusCode),
        assertions: outcomes,
      );
    }

    return LocalCheckResult(
      status: MonitorStatus.up,
      httpStatusCode: statusCode,
      totalMs: totalMs,
      errorSummary: null,
      assertions: outcomes,
    );
  }

  LocalAssertionOutcome _evaluateOne(
    Assertion assertion, {
    required int? statusCode,
    required int totalMs,
    required Map<String, String> headers,
    required String body,
    required Object? Function() getJson,
    required bool Function() isJsonValid,
  }) {
    final expected = assertion.expectedValue ?? '';
    return switch (assertion.type) {
      AssertionType.statusCode => _evalStatusCode(
        assertion,
        statusCode,
        expected,
      ),
      AssertionType.maxLatencyMs => _evalMaxLatency(
        assertion,
        totalMs,
        expected,
      ),
      AssertionType.header => _evalHeader(assertion, headers, expected),
      AssertionType.regex => _evalRegex(assertion, body, expected),
      AssertionType.jsonPath => _evalJsonPath(
        assertion,
        getJson,
        isJsonValid,
        expected,
      ),
      AssertionType.minSslDays => LocalAssertionOutcome(
        assertion: assertion,
        passed: true,
        skipped: true,
        message: _l.localSslUnavailable,
      ),
    };
  }

  LocalAssertionOutcome _evalStatusCode(
    Assertion assertion,
    int? statusCode,
    String expected,
  ) {
    if (statusCode == null) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localNoHttpCode,
      );
    }
    final expectedNum = int.tryParse(expected);
    final passed = switch (assertion.op) {
      AssertionOperator.equals =>
        expectedNum != null
            ? statusCode == expectedNum
            : '$statusCode' == expected,
      AssertionOperator.notEquals =>
        expectedNum != null
            ? statusCode != expectedNum
            : '$statusCode' != expected,
      AssertionOperator.lessThanOrEqual =>
        expectedNum != null && statusCode <= expectedNum,
      AssertionOperator.greaterThanOrEqual =>
        expectedNum != null && statusCode >= expectedNum,
      _ => '$statusCode' == expected,
    };
    return LocalAssertionOutcome(
      assertion: assertion,
      passed: passed,
      message: passed
          ? _l.localHttpCode(statusCode)
          : _l.localHttpCodeExpected(statusCode, expected),
    );
  }

  LocalAssertionOutcome _evalMaxLatency(
    Assertion assertion,
    int totalMs,
    String expected,
  ) {
    final limit = int.tryParse(expected);
    if (limit == null) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localInvalidLatencyLimit(expected),
      );
    }
    final passed = totalMs <= limit;
    return LocalAssertionOutcome(
      assertion: assertion,
      passed: passed,
      message: passed
          ? _l.localLatencyOk(totalMs, limit)
          : _l.localLatencyTooHigh(totalMs, limit),
    );
  }

  LocalAssertionOutcome _evalHeader(
    Assertion assertion,
    Map<String, String> headers,
    String expected,
  ) {
    final name = assertion.target?.trim() ?? '';
    final actual = headers[name.toLowerCase()];
    if (assertion.op == AssertionOperator.exists) {
      final passed = actual != null;
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: passed,
        message: passed
            ? _l.localHeaderPresent(name)
            : _l.localHeaderMissing(name),
      );
    }
    if (actual == null) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localHeaderMissing(name),
      );
    }
    final passed = _compareString(actual, assertion.op, expected);
    return LocalAssertionOutcome(
      assertion: assertion,
      passed: passed,
      message: passed
          ? _l.localHeaderValid(name)
          : _l.localHeaderInvalid(name, actual, expected),
    );
  }

  LocalAssertionOutcome _evalRegex(
    Assertion assertion,
    String body,
    String pattern,
  ) {
    try {
      final passed = RegExp(pattern).hasMatch(body);
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: passed,
        message: passed
            ? _l.localBodyMatches(pattern)
            : _l.localBodyDoesNotMatch(pattern),
      );
    } on FormatException {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localInvalidRegex(pattern),
      );
    }
  }

  LocalAssertionOutcome _evalJsonPath(
    Assertion assertion,
    Object? Function() getJson,
    bool Function() isJsonValid,
    String expected,
  ) {
    final path = assertion.target?.trim() ?? '';
    if (!isJsonValid()) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localInvalidJson,
      );
    }
    final resolved = resolveJsonPath(getJson(), path);
    if (assertion.op == AssertionOperator.exists) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: resolved.found,
        message: resolved.found
            ? _l.localJsonPathExists(path)
            : _l.localJsonPathMissing(path),
      );
    }
    if (!resolved.found) {
      return LocalAssertionOutcome(
        assertion: assertion,
        passed: false,
        message: _l.localJsonPathMissing(path),
      );
    }
    final actual = resolved.value;
    final actualText = actual == null ? 'null' : '$actual';
    final passed = _compareDynamic(actual, actualText, assertion.op, expected);
    return LocalAssertionOutcome(
      assertion: assertion,
      passed: passed,
      message: passed
          ? _l.localJsonPathValue(path, actualText)
          : _l.localJsonPathUnexpected(path, actualText, expected),
    );
  }

  bool _compareDynamic(
    Object? actual,
    String actualText,
    AssertionOperator op,
    String expected,
  ) {
    if (op == AssertionOperator.lessThanOrEqual ||
        op == AssertionOperator.greaterThanOrEqual) {
      final left = actual is num
          ? actual.toDouble()
          : double.tryParse(actualText);
      final right = double.tryParse(expected);
      if (left == null || right == null) return false;
      return op == AssertionOperator.lessThanOrEqual
          ? left <= right
          : left >= right;
    }
    return _compareString(actualText, op, expected);
  }

  bool _compareString(String actual, AssertionOperator op, String expected) {
    return switch (op) {
      AssertionOperator.equals => actual == expected,
      AssertionOperator.notEquals => actual != expected,
      AssertionOperator.contains => actual.contains(expected),
      AssertionOperator.matches => _tryRegex(expected, actual),
      AssertionOperator.lessThanOrEqual =>
        (double.tryParse(actual) ?? double.nan) <=
            (double.tryParse(expected) ?? double.nan),
      AssertionOperator.greaterThanOrEqual =>
        (double.tryParse(actual) ?? double.nan) >=
            (double.tryParse(expected) ?? double.nan),
      AssertionOperator.exists => true,
    };
  }

  bool _tryRegex(String pattern, String value) {
    try {
      return RegExp(pattern).hasMatch(value);
    } on FormatException {
      return false;
    }
  }

  Map<String, String> _normalizeHeaders(Map<String, List<String>> raw) => {
    for (final entry in raw.entries)
      entry.key.toLowerCase(): entry.value.join(', '),
  };

  String _describeDioError(DioException error) => switch (error.type) {
    DioExceptionType.connectionTimeout ||
    DioExceptionType.sendTimeout ||
    DioExceptionType.receiveTimeout => _l.localTimeout,
    DioExceptionType.badCertificate => _l.localBadCertificate,
    DioExceptionType.connectionError => _l.localConnectionError,
    DioExceptionType.cancel => _l.localCancelled,
    _ => _l.localNetworkError,
  };
}

/// Lightweight JSONPath evaluator supporting `$`, `.prop`, `[index]`, and
/// `['prop']` / `["prop"]` segments.
({bool found, Object? value}) resolveJsonPath(Object? root, String path) {
  final trimmed = path.trim();
  if (trimmed.isEmpty || !trimmed.startsWith(r'$')) {
    return (found: false, value: null);
  }
  if (trimmed == r'$') return (found: true, value: root);

  var current = root;
  var i = 1;
  while (i < trimmed.length) {
    final ch = trimmed[i];
    if (ch == '.') {
      i++;
      final start = i;
      while (i < trimmed.length && trimmed[i] != '.' && trimmed[i] != '[') {
        i++;
      }
      if (i == start) return (found: false, value: null);
      final key = trimmed.substring(start, i);
      if (current is Map && current.containsKey(key)) {
        current = current[key];
      } else {
        return (found: false, value: null);
      }
    } else if (ch == '[') {
      final close = trimmed.indexOf(']', i);
      if (close < 0) return (found: false, value: null);
      final inside = trimmed.substring(i + 1, close).trim();
      i = close + 1;
      if (inside.length >= 2 &&
          ((inside.startsWith("'") && inside.endsWith("'")) ||
              (inside.startsWith('"') && inside.endsWith('"')))) {
        final key = inside.substring(1, inside.length - 1);
        if (current is Map && current.containsKey(key)) {
          current = current[key];
        } else {
          return (found: false, value: null);
        }
      } else {
        final index = int.tryParse(inside);
        if (index == null ||
            current is! List ||
            index < 0 ||
            index >= current.length) {
          return (found: false, value: null);
        }
        current = current[index];
      }
    } else {
      return (found: false, value: null);
    }
  }
  return (found: true, value: current);
}
