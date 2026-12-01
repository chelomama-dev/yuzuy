import 'package:dio/dio.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

/// Builds the `dio` instance used for every call to the Yuzuy API.
Dio createDio(AppConfig config, Authenticator authenticator) {
  final dio = Dio(
    BaseOptions(
      baseUrl: config.apiBaseUrl,
      connectTimeout: const Duration(seconds: 10),
      sendTimeout: const Duration(seconds: 15),
      // `check-now` may take as long as the 30 s monitor timeout.
      receiveTimeout: const Duration(seconds: 45),
    ),
  );
  dio.interceptors.add(AuthInterceptor(authenticator));
  return dio;
}

class AuthInterceptor extends Interceptor {
  AuthInterceptor(this._authenticator);

  final Authenticator _authenticator;

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    try {
      options.headers.addAll(await _authenticator.authHeaders());
      handler.next(options);
    } on Object catch (error) {
      handler.reject(DioException(requestOptions: options, error: error));
    }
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
