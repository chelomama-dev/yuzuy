import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/auth/authenticator.dart';

import '../../support/fake_http_adapter.dart';

/// Answers each request with the next status code of [statuses].
class _SequenceAdapter implements HttpClientAdapter {
  _SequenceAdapter(this.statuses);

  final List<int> statuses;
  final requests = <RequestOptions>[];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    final status = statuses[requests.length - 1];
    return ResponseBody.fromString(
      jsonEncode({'status': status}),
      status,
      headers: {
        Headers.contentTypeHeader: ['application/json'],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

/// Hands out `token-N`, bumping N on every forced refresh.
class _FakeAuthenticator implements Authenticator {
  var token = 1;
  var cleared = false;
  Object? headersError;
  Object? refreshError;

  @override
  Future<Map<String, String>> authHeaders() async {
    if (headersError case final error?) throw error;
    return {'Authorization': 'Bearer token-$token'};
  }

  @override
  Future<void> forceRefresh() async {
    if (refreshError case final error?) throw error;
    token++;
  }

  @override
  Future<void> clearSession() async => cleared = true;

  @override
  Future<bool> isSignedIn() async => !cleared;

  @override
  Future<void> signIn() async {}

  @override
  Future<void> signOut() async {}
}

void main() {
  late _FakeAuthenticator auth;
  late int expirations;

  setUp(() {
    auth = _FakeAuthenticator();
    expirations = 0;
  });

  ApiClient client(HttpClientAdapter adapter) => ApiClient(
    createDio(testConfig, auth, onSessionExpired: () => expirations++)
      ..httpClientAdapter = adapter,
  );

  Future<ApiException> failure(ApiClient api) async {
    try {
      await api.getJson('/api/me');
    } on ApiException catch (e) {
      return e;
    }
    throw StateError('Expected an ApiException');
  }

  test('renews the token and retries once after a 401', () async {
    final adapter = _SequenceAdapter([401, 200]);

    final body = await client(adapter).getJson('/api/me');

    expect(body, {'status': 200});
    expect(adapter.requests, hasLength(2));
    expect(adapter.requests.last.headers['Authorization'], 'Bearer token-2');
    expect(expirations, 0);
  });

  test('ends the session when the API still refuses the new token', () async {
    final adapter = _SequenceAdapter([401, 401]);

    final error = await failure(client(adapter));

    expect(error.statusCode, 401);
    expect(adapter.requests, hasLength(2));
    expect(auth.cleared, isTrue);
    expect(expirations, 1);
  });

  test('ends the session when the refresh token is rejected', () async {
    auth.refreshError = const SessionExpiredException();

    final error = await failure(client(_SequenceAdapter([401])));

    expect(error.statusCode, 401);
    expect(expirations, 1);
  });

  test(
    'ends the session when the token cannot be renewed before sending',
    () async {
      auth.headersError = const SessionExpiredException();
      final adapter = _SequenceAdapter([200]);

      final error = await failure(client(adapter));

      expect(error.statusCode, 401);
      expect(adapter.requests, isEmpty);
      expect(expirations, 1);
    },
  );

  test(
    'keeps the session when renewal fails without network, so retry works',
    () async {
      auth.headersError = const AuthException('Sin red');
      final adapter = _SequenceAdapter([200]);
      final api = client(adapter);

      final error = await failure(api);
      expect(error.statusCode, isNull);
      expect(expirations, 0);

      auth.headersError = null;
      expect(await api.getJson('/api/me'), {'status': 200});
    },
  );
}
