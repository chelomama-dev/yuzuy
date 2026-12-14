import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/auth/authenticator.dart';

import '../../support/l10n.dart';
import '../../support/fake_http_adapter.dart';

void main() {
  test('uses the configured base URL and adds the auth headers', () async {
    final adapter = FakeHttpAdapter(json: {'ok': true});
    final client = fakeApiClient(
      adapter,
      authenticator: const StaticAuthenticator({
        'Authorization': 'Bearer test',
      }),
    );

    await client.getJson('/api/me');

    expect(adapter.last.uri.toString(), 'http://api.test/api/me');
    expect(adapter.last.headers['Authorization'], 'Bearer test');
  });

  test('sends the UI language as Accept-Language', () async {
    final adapter = FakeHttpAdapter(json: {'ok': true});
    var language = 'en';
    final client = fakeApiClient(adapter, language: () => language);

    await client.getJson('/api/me');
    expect(adapter.last.headers['Accept-Language'], 'en');

    language = 'es';
    await client.getJson('/api/me');
    expect(adapter.last.headers['Accept-Language'], 'es');
  });

  test('field errors are named in the UI language', () async {
    const error = ApiException(
      statusCode: 400,
      errors: {
        'timeZone': ['Invalid.'],
      },
    );

    expect(error.userMessage(en), 'Invalid data. Check: time zone.');
    expect(error.userMessage(es), 'Datos no válidos. Revisa: zona horaria.');
  });

  test('dev authenticator sends the X-Dev-User headers', () async {
    const authenticator = DevHeaderAuthenticator(
      userId: 'u-1',
      email: 'ada@getyuzuy.com',
      name: 'Ada',
    );

    expect(await authenticator.authHeaders(), {
      'X-Dev-User-Id': 'u-1',
      'X-Dev-User-Email': 'ada@getyuzuy.com',
      'X-Dev-User-Name': 'Ada',
    });
  });

  group('errors', () {
    Future<ApiException> failure(FakeHttpAdapter adapter) async {
      try {
        await fakeApiClient(adapter).getJson('/api/me');
      } on ApiException catch (e) {
        return e;
      }
      throw StateError('Expected an ApiException');
    }

    test('shows the server detail for 409, which is in Spanish', () async {
      final error = await failure(
        FakeHttpAdapter(
          status: 409,
          json: {
            'title': 'Conflict',
            'status': 409,
            'detail': 'El equipo debe tener al menos un administrador.',
          },
        ),
      );

      expect(error.statusCode, 409);
      expect(
        error.userMessage(es),
        'El equipo debe tener al menos un administrador.',
      );
    });

    test('keeps the validation errors of a 400', () async {
      final error = await failure(
        FakeHttpAdapter(
          status: 400,
          json: {
            'title': 'Bad Request',
            'status': 400,
            'errors': {
              'url': ['Invalid URL.'],
            },
          },
        ),
      );

      expect(error.errors, {
        'url': ['Invalid URL.'],
      });
      expect(error.userMessage(es), 'Datos no válidos. Revisa: URL.');
    });

    test('does not show English server details for other statuses', () async {
      final error = await failure(
        FakeHttpAdapter(
          status: 404,
          json: {'status': 404, 'detail': 'Team x was not found.'},
        ),
      );

      expect(error.statusCode, 404);
      expect(
        error.userMessage(es),
        'No se ha encontrado. Puede que se haya eliminado.',
      );
    });

    test('maps connection failures to a Spanish message', () async {
      final error = await failure(
        FakeHttpAdapter(error: DioExceptionType.connectionError),
      );

      expect(error.statusCode, isNull);
      expect(error.userMessage(es), 'No se puede conectar con el servidor.');
    });

    test('rejects a body that is not a JSON object', () async {
      expect(
        () => fakeApiClient(FakeHttpAdapter(json: [1])).getJson('/api/me'),
        throwsA(isA<ApiException>()),
      );
    });
  });
}
