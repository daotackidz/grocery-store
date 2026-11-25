import 'package:dio/dio.dart';

import 'config.dart';
import 'models.dart';
import 'token_store.dart';

class ApiException implements Exception {
  ApiException(
    this.message, {
    this.code,
    this.status,
    this.errors = const {},
    this.errorLists = const {},
    this.details,
  });

  final String message;
  final String? code;
  final int? status;
  final Map<String, String> errors;
  final Map<String, List<String>> errorLists;
  final Map<String, dynamic>? details;

  factory ApiException.from(Object e) {
    if (e is ApiException) return e;
    if (e is DioException) {
      final data = e.response?.data;
      if (data is Map) {
        final errs = <String, String>{};
        final lists = <String, List<String>>{};
        final raw = data['errors'];
        if (raw is Map) {
          raw.forEach((k, v) {
            if (v is List && v.isNotEmpty) {
              errs['$k'] = '${v.first}';
              lists['$k'] = [for (final x in v) '$x'];
            }
          });
        }
        return ApiException(
          (data['detail'] as String?) ?? 'Đã xảy ra lỗi. Vui lòng thử lại.',
          code: data['code'] as String?,
          status: e.response?.statusCode,
          errors: errs,
          errorLists: lists,
          details: data['details'] is Map
              ? Map<String, dynamic>.from(data['details'] as Map)
              : null,
        );
      }
      if (e.response == null) {
        return ApiException('Không kết nối được máy chủ', code: 'NETWORK');
      }
    }
    return ApiException('Đã xảy ra lỗi. Vui lòng thử lại.');
  }

  @override
  String toString() => message;
}

/// Gắn header, tự refresh token một lần khi 401 rồi gửi lại request.
class AuthInterceptor extends Interceptor {
  AuthInterceptor({
    required this.tokens,
    required this.refreshDio,
    required this.onRefreshed,
    required this.onSessionExpired,
  });

  final TokenStore tokens;
  final Dio refreshDio;
  final void Function(AuthSession) onRefreshed;
  final void Function() onSessionExpired;
  late Dio dio;
  Future<String?>? _refreshing;

  static const _publicPaths = ['/api/auth/login', '/api/auth/refresh'];
  static const _hardExpiry = {
    'TOKEN_VERSION_MISMATCH',
    'REFRESH_TOKEN_INVALID',
  };

  @override
  Future<void> onRequest(
    RequestOptions options,
    RequestInterceptorHandler handler,
  ) async {
    options.headers['X-Client'] = 'App';
    if (!_publicPaths.contains(options.path) &&
        !options.headers.containsKey('Authorization')) {
      final t = await tokens.readAccess();
      if (t != null) options.headers['Authorization'] = 'Bearer $t';
    }
    handler.next(options);
  }

  @override
  Future<void> onError(
    DioException err,
    ErrorInterceptorHandler handler,
  ) async {
    final req = err.requestOptions;
    if (err.response?.statusCode != 401 || _publicPaths.contains(req.path)) {
      return handler.next(err);
    }
    final data = err.response?.data;
    final code = data is Map ? data['code'] as String? : null;
    if (code == 'TOKEN_VERSION_MISMATCH' || req.extra['retried'] == true) {
      await tokens.clear();
      onSessionExpired();
      return handler.next(err);
    }
    try {
      final access = await (_refreshing ??= _refresh().whenComplete(
        () => _refreshing = null,
      ));
      if (access == null) return handler.next(err);
      req.extra['retried'] = true;
      req.headers['Authorization'] = 'Bearer $access';
      handler.resolve(await dio.fetch(req));
    } on DioException catch (e) {
      handler.next(e);
    }
  }

  Future<String?> _refresh() async {
    final refresh = await tokens.readRefresh();
    if (refresh == null) {
      onSessionExpired();
      return null;
    }
    try {
      final res = await refreshDio.post<Map<String, dynamic>>(
        '/api/auth/refresh',
        data: {'refreshToken': refresh},
      );
      final s = AuthSession.fromJson(res.data!);
      await tokens.save(s.accessToken, s.refreshToken);
      onRefreshed(s);
      return s.accessToken;
    } on DioException catch (e) {
      final status = e.response?.statusCode;
      final data = e.response?.data;
      final code = data is Map ? data['code'] as String? : null;
      if (status == 401 || status == 403 || _hardExpiry.contains(code)) {
        await tokens.clear();
        onSessionExpired();
        return null;
      }
      rethrow;
    }
  }
}

Dio createApiClient({
  required TokenStore tokens,
  required void Function(AuthSession) onRefreshed,
  required void Function() onSessionExpired,
  String baseUrl = apiUrl,
}) {
  final opts = BaseOptions(
    baseUrl: baseUrl,
    connectTimeout: const Duration(seconds: 10),
    receiveTimeout: const Duration(seconds: 20),
    headers: {'X-Client': 'App'},
  );
  final dio = Dio(opts);
  final interceptor = AuthInterceptor(
    tokens: tokens,
    refreshDio: Dio(opts),
    onRefreshed: onRefreshed,
    onSessionExpired: onSessionExpired,
  )..dio = dio;
  dio.interceptors.add(interceptor);
  return dio;
}
