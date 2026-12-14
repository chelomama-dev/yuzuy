import 'dart:typed_data';

import '../../support/l10n.dart';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/local_checker/local_check_runner.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

class _StubAdapter implements HttpClientAdapter {
  _StubAdapter({
    this.statusCode = 200,
    this.body = '',
    this.headers = const {},
    this.errorType,
  });

  int statusCode;
  String body;
  Map<String, List<String>> headers;
  DioExceptionType? errorType;
  RequestOptions? lastRequest;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    lastRequest = options;
    if (errorType case final type?) {
      throw DioException(requestOptions: options, type: type);
    }
    return ResponseBody.fromString(body, statusCode, headers: headers);
  }

  @override
  void close({bool force = false}) {}
}

MonitorDetail _monitor(List<Assertion> assertions) => MonitorDetail(
  monitorId: 'm-1',
  projectId: null,
  name: 'Local API',
  url: 'https://local.test/health',
  httpMethod: 'GET',
  intervalSeconds: 300,
  timeoutMs: 5000,
  status: MonitorStatus.up,
  isPaused: false,
  lastCheckedAt: null,
  lastTotalMs: null,
  uptime24hPercent: null,
  sslDaysRemaining: null,
  createdAt: DateTime.utc(2026, 12, 1),
  headerNames: const [],
  hasBody: false,
  sslIssuer: null,
  sslExpiresAt: null,
  assertions: assertions,
);

void main() {
  group('LocalCheckRunner', () {
    test(
      'passes statusCode, maxLatencyMs, jsonPath, regex and header',
      () async {
        final adapter = _StubAdapter(
          statusCode: 200,
          headers: const {
            'content-type': ['application/json; charset=utf-8'],
            'x-env': ['staging'],
          },
          body: '{"status":"ok","items":[{"count":3}]}',
        );
        final dio = Dio()..httpClientAdapter = adapter;
        final runner = LocalCheckRunner(dio: dio, texts: () => es);

        final result = await runner.run(
          _monitor(const [
            Assertion(
              type: AssertionType.statusCode,
              op: AssertionOperator.equals,
              expectedValue: '200',
              severity: AssertionSeverity.down,
            ),
            Assertion(
              type: AssertionType.maxLatencyMs,
              op: AssertionOperator.lessThanOrEqual,
              expectedValue: '5000',
              severity: AssertionSeverity.degraded,
            ),
            Assertion(
              type: AssertionType.jsonPath,
              target: r'$.status',
              op: AssertionOperator.equals,
              expectedValue: 'ok',
              severity: AssertionSeverity.down,
            ),
            Assertion(
              type: AssertionType.jsonPath,
              target: r'$.items[0].count',
              op: AssertionOperator.greaterThanOrEqual,
              expectedValue: '1',
              severity: AssertionSeverity.degraded,
            ),
            Assertion(
              type: AssertionType.regex,
              op: AssertionOperator.matches,
              expectedValue: '"status":"ok"',
              severity: AssertionSeverity.down,
            ),
            Assertion(
              type: AssertionType.header,
              target: 'X-Env',
              op: AssertionOperator.equals,
              expectedValue: 'staging',
              severity: AssertionSeverity.down,
            ),
            Assertion(
              type: AssertionType.minSslDays,
              op: AssertionOperator.greaterThanOrEqual,
              expectedValue: '14',
              severity: AssertionSeverity.degraded,
            ),
          ]),
        );

        expect(
          adapter.lastRequest?.uri.toString(),
          'https://local.test/health',
        );
        expect(adapter.lastRequest?.method, 'GET');
        expect(result.status, MonitorStatus.up);
        expect(result.httpStatusCode, 200);
        expect(result.errorSummary, isNull);
        expect(result.assertions, hasLength(7));
        expect(result.assertions.last.skipped, isTrue);
      },
    );

    test('prioritizes down over degraded failures', () {
      final runner = LocalCheckRunner(texts: () => es);
      final result = runner.evaluateResponse(
        assertions: const [
          Assertion(
            type: AssertionType.maxLatencyMs,
            op: AssertionOperator.lessThanOrEqual,
            expectedValue: '100',
            severity: AssertionSeverity.degraded,
          ),
          Assertion(
            type: AssertionType.jsonPath,
            target: r'$.status',
            op: AssertionOperator.equals,
            expectedValue: 'ok',
            severity: AssertionSeverity.down,
          ),
        ],
        statusCode: 200,
        totalMs: 250,
        headers: const {},
        body: '{"status":"error"}',
      );

      expect(result.status, MonitorStatus.down);
      expect(result.errorSummary, contains(r'$.status'));
    });

    test('reports degraded when only degraded assertions fail', () {
      final runner = LocalCheckRunner(texts: () => es);
      final result = runner.evaluateResponse(
        assertions: const [
          Assertion(
            type: AssertionType.statusCode,
            op: AssertionOperator.equals,
            expectedValue: '200',
            severity: AssertionSeverity.down,
          ),
          Assertion(
            type: AssertionType.maxLatencyMs,
            op: AssertionOperator.lessThanOrEqual,
            expectedValue: '100',
            severity: AssertionSeverity.degraded,
          ),
        ],
        statusCode: 200,
        totalMs: 320,
        headers: const {},
        body: '',
      );

      expect(result.status, MonitorStatus.degraded);
      expect(result.errorSummary, contains('320 ms'));
    });

    test('reports down on network timeout or connection error', () async {
      final adapter = _StubAdapter(
        errorType: DioExceptionType.connectionTimeout,
      );
      final dio = Dio()..httpClientAdapter = adapter;
      final runner = LocalCheckRunner(dio: dio, texts: () => es);

      final result = await runner.run(_monitor(const []));

      expect(result.status, MonitorStatus.down);
      expect(result.httpStatusCode, isNull);
      expect(result.errorSummary, 'Tiempo de espera agotado.');
    });
  });

  group('resolveJsonPath', () {
    test('resolves nested objects, bracket keys and array indices', () {
      final data = {
        'data': {
          'users': [
            {'name': 'Ada', 'meta-id': 42},
          ],
        },
      };

      expect(resolveJsonPath(data, r'$.data.users[0].name'), (
        found: true,
        value: 'Ada',
      ));
      expect(resolveJsonPath(data, r"$.data.users[0]['meta-id']"), (
        found: true,
        value: 42,
      ));
      expect(resolveJsonPath(data, r'$.data.users[5].name').found, isFalse);
      expect(resolveJsonPath(data, 'invalid').found, isFalse);
    });
  });
}
