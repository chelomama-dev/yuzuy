import 'package:dio/dio.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

/// Builds the `dio` instance used for every call to the Yuzuy API.
///
/// [onSessionExpired] runs when the session can't be renewed any more, so the
/// app can send the user back to sign-in instead of showing a dead end.
/// [language] is sent as `Accept-Language`, so the API's `409`/`429`
/// details come back in the UI language.
Dio createDio(
  AppConfig config,
  Authenticator authenticator, {
  void Function()? onSessionExpired,
  String Function()? language,
}) {
  final dio = Dio(
    BaseOptions(
      baseUrl: config.apiBaseUrl,
      connectTimeout: const Duration(seconds: 10),
      sendTimeout: const Duration(seconds: 15),
      // `check-now` may take as long as the 30 s monitor timeout.
      receiveTimeout: const Duration(seconds: 45),
    ),
  );
  if (language != null) {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          options.headers['Accept-Language'] = language();
          handler.next(options);
        },
      ),
    );
  }
  dio.interceptors.add(
    AuthInterceptor(dio, authenticator, onSessionExpired: onSessionExpired),
  );
  return dio;
}

/// Adds the credentials to every request. On a `401` it renews the token and
/// retries once; if the API still refuses it, the session is over.
class AuthInterceptor extends Interceptor {
  AuthInterceptor(this._dio, this._authenticator, {this.onSessionExpired});

  static const _retriedKey = 'yuzuy.auth.retried';

  final Dio _dio;
  final Authenticator _authenticator;
  final void Function()? onSessionExpired;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    try {
      options.headers.addAll(await _authenticator.authHeaders());
      handler.next(options);
    } on Object catch (error) {
      if (error is SessionExpiredException) onSessionExpired?.call();
      handler.reject(DioException(requestOptions: options, error: error));
    }
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final options = err.requestOptions;
    if (err.response?.statusCode != 401) return handler.next(err);

    if (options.extra[_retriedKey] == true) {
      await _expire();
      return handler.next(err);
    }

    try {
      await _authenticator.forceRefresh();
      options.extra[_retriedKey] = true;
      handler.resolve(await _dio.fetch<Object?>(options));
    } on SessionExpiredException catch (error) {
      onSessionExpired?.call();
      handler.next(err.copyWith(error: error));
    } on DioException catch (retryError) {
      handler.next(retryError);
    } on Object catch (error) {
      // Transient (no network): keep the session so "Reintentar" works.
      handler.next(err.copyWith(error: error));
    }
  }

  Future<void> _expire() async {
    await _authenticator.clearSession();
    onSessionExpired?.call();
  }
}

/// Thin JSON wrapper over `dio` that only throws [ApiException].
class ApiClient {
  ApiClient(this._dio);

  final Dio _dio;

  Future<Map<String, dynamic>> getJson(
    String path, {
    Map<String, Object?>? query,
  }) => _object(() => _dio.get<Object?>(path, queryParameters: query));

  Future<Map<String, dynamic>> postJson(String path, {Object? body}) =>
      _object(() => _dio.post<Object?>(path, data: body));

  Future<Map<String, dynamic>> patchJson(String path, {Object? body}) =>
      _object(() => _dio.patch<Object?>(path, data: body));

  /// POST for endpoints that answer `204 No Content`.
  Future<void> post(String path) => _send(() => _dio.post<Object?>(path));

  /// PUT for endpoints that answer `204 No Content`.
  Future<void> put(String path, {Object? body}) =>
      _send(() => _dio.put<Object?>(path, data: body));

  Future<void> delete(String path) => _send(() => _dio.delete<Object?>(path));

  Future<Map<String, dynamic>> _object(
    Future<Response<Object?>> Function() request,
  ) async {
    final response = await _send(request);
    final data = response.data;
    if (data is Map<String, dynamic>) return data;
    throw ApiException(statusCode: response.statusCode);
  }

  Future<Response<Object?>> _send(
    Future<Response<Object?>> Function() request,
  ) async {
    try {
      return await request();
    } on DioException catch (e) {
      throw _toApiException(e);
    }
  }

  static ApiException _toApiException(DioException e) {
    if (e.error is SessionExpiredException) {
      return const ApiException(statusCode: 401);
    }
    final response = e.response;
    if (response == null) return const ApiException();

    final data = response.data;
    if (data is! Map) return ApiException(statusCode: response.statusCode);

    final detail = data['detail'];
    final errors = data['errors'];
    return ApiException(
      statusCode: response.statusCode,
      detail: detail is String ? detail : null,
      errors: {
        if (errors is Map)
          for (final entry in errors.entries)
            if (entry.value case final List<dynamic> messages)
              '${entry.key}': [for (final message in messages) '$message'],
      },
    );
  }
}
