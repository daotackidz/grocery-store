import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/api_client.dart';

import 'support/fakes.dart';

void main() {
  late MemoryTokens tokens;
  late FakeAdapter adapter;
  late Dio dio;
  var expired = 0;
  var refreshed = 0;

  Dio build(ResponseBody Function(RequestOptions) h) {
    adapter = FakeAdapter(h);
    final d = createApiClient(
      tokens: tokens,
      baseUrl: 'http://x',
      onRefreshed: (_) => refreshed++,
      onSessionExpired: () => expired++,
    );
    d.httpClientAdapter = adapter;
    // refreshDio dùng chung adapter giả
    (d.interceptors.whereType<AuthInterceptor>().first)
            .refreshDio
            .httpClientAdapter =
        adapter;
    return d;
  }

  setUp(() {
    tokens = MemoryTokens('old', 'r1');
    expired = 0;
    refreshed = 0;
  });

  test('gắn X-Client và Bearer', () async {
    dio = build((o) => json(200, {'ok': true}));
    await dio.get('/api/me');
    expect(adapter.calls.single.headers['X-Client'], 'App');
    expect(adapter.calls.single.headers['Authorization'], 'Bearer old');
  });

  test('401 thì refresh một lần rồi gửi lại với token mới', () async {
    dio = build((o) {
      if (o.path == '/api/auth/refresh') {
        return json(200, authBody('new', 'r2'));
      }
      return o.headers['Authorization'] == 'Bearer new'
          ? json(200, {'ok': true})
          : json(401, {'code': 'UNAUTHENTICATED'});
    });
    final res = await dio.get('/api/me');
    expect(res.statusCode, 200);
    expect(tokens.access, 'new');
    expect(tokens.refresh, 'r2');
    expect(refreshed, 1);
    expect(expired, 0);
  });

  test('nhiều request 401 song song chỉ refresh một lần', () async {
    dio = build((o) {
      if (o.path == '/api/auth/refresh') {
        return json(200, authBody('new', 'r2'));
      }
      return o.headers['Authorization'] == 'Bearer new'
          ? json(200, {'ok': true})
          : json(401, {'code': 'UNAUTHENTICATED'});
    });
    await Future.wait([
      dio.get('/api/a'),
      dio.get('/api/b'),
      dio.get('/api/c'),
    ]);
    expect(adapter.calls.where((c) => c.path == '/api/auth/refresh').length, 1);
  });

  test('refresh thất bại thì xóa phiên và báo hết hạn', () async {
    dio = build((o) {
      if (o.path == '/api/auth/refresh') {
        return json(401, {'code': 'REFRESH_TOKEN_INVALID'});
      }
      return json(401, {'code': 'UNAUTHENTICATED'});
    });
    await expectLater(dio.get('/api/me'), throwsA(isA<DioException>()));
    expect(tokens.refresh, isNull);
    expect(expired, 1);
  });

  test('TOKEN_VERSION_MISMATCH về đăng nhập, không refresh', () async {
    dio = build((o) => json(401, {'code': 'TOKEN_VERSION_MISMATCH'}));
    await expectLater(dio.get('/api/me'), throwsA(isA<DioException>()));
    expect(adapter.calls.where((c) => c.path == '/api/auth/refresh'), isEmpty);
    expect(expired, 1);
  });

  test(
    'sai mật khẩu (401 AUTH_INVALID) ở login không kích hoạt refresh',
    () async {
      dio = build((o) => json(401, {'code': 'AUTH_INVALID', 'detail': 'Sai'}));
      await expectLater(
        dio.post('/api/auth/login'),
        throwsA(isA<DioException>()),
      );
      expect(adapter.calls.length, 1);
      expect(expired, 0);
    },
  );
}
