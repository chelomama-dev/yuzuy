import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

const testConfig = AppConfig(apiBaseUrl: 'http://api.test', demoMode: false);

class StaticAuthenticator implements Authenticator {
  const StaticAuthenticator(this.headers);

  final Map<String, String> headers;

  @override
  Future<bool> isSignedIn() async => true;

  @override
  Future<void> signIn() async {}

  @override
  Future<void> signOut() async {}

  @override
  Future<void> clearSession() async {}

  @override
  Future<void> forceRefresh() async {}

  @override
  Future<Map<String, String>> authHeaders() async => headers;
}

/// Records every request and answers with a canned response.
class FakeHttpAdapter implements HttpClientAdapter {
  FakeHttpAdapter({this.status = 200, this.json, this.error});

  int status;
  Object? json;
  DioExceptionType? error;
  final requests = <RequestOptions>[];

  RequestOptions get last => requests.last;

  /// The request body as it would travel over the wire.
  Object? get lastBody => jsonDecode(jsonEncode(last.data));

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    requests.add(options);
    final failure = error;
    if (failure != null) {
      throw DioException(requestOptions: options, type: failure);
    }
    return ResponseBody.fromString(
      json == null ? '' : jsonEncode(json),
      status,
      headers: {
        Headers.contentTypeHeader: [
          status >= 400 ? 'application/problem+json' : 'application/json',
        ],
      },
    );
  }

  @override
  void close({bool force = false}) {}
}

ApiClient fakeApiClient(
  FakeHttpAdapter adapter, {
  Authenticator authenticator = const StaticAuthenticator({}),
  String Function()? language,
}) {
  final dio = createDio(testConfig, authenticator, language: language)
    ..httpClientAdapter = adapter;
  return ApiClient(dio);
}
