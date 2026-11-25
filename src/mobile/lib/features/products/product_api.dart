import 'dart:async';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../../core/models.dart';
import '../scan/scan_logic.dart';

const networkMessage = 'Không kết nối được máy chủ';

/// Lỗi mạng, timeout, 5xx đều hiện cùng một thông báo.
String friendlyError(ApiException e) =>
    (e.code == 'NETWORK' || (e.status ?? 0) >= 500)
    ? networkMessage
    : e.message;

class ProductPage {
  ProductPage(this.items, this.page, this.totalPages);
  final List<Product> items;
  final int page, totalPages;
}

class SaveWarning {
  SaveWarning(this.code, this.message, {this.productId, this.hasBarcode});
  final String code, message;
  final int? productId;
  final bool? hasBarcode;
}

class SaveResult {
  SaveResult(this.product, this.warnings);
  final Product product;
  final List<SaveWarning> warnings;
}

class ProductApi {
  ProductApi(this._dio);
  final Dio _dio;

  // Chặn treo vô hạn kể cả khi adapter không tự timeout.
  static const _guard = Duration(seconds: 20);

  Future<T> _run<T>(Future<T> Function() f) async {
    try {
      return await f().timeout(_guard);
    } on TimeoutException {
      throw ApiException(networkMessage, code: 'NETWORK');
    } catch (e) {
      if (e is DioException && CancelToken.isCancel(e)) rethrow;
      throw ApiException.from(e);
    }
  }

  Future<LookupResult> lookup(String q) async {
    try {
      final res = await _dio
          .get<Map<String, dynamic>>(
            '/api/products/lookup',
            queryParameters: {'q': q},
          )
          .timeout(const Duration(seconds: 3));
      return LookupResult(
        LookupKind.found,
        product: Product.fromJson(res.data!),
      );
    } catch (e) {
      return lookupErrorResult(
        e is TimeoutException
            ? ApiException(networkMessage, code: 'NETWORK')
            : ApiException.from(e),
      );
    }
  }

  Future<ProductPage> list({
    String? search,
    int? categoryId,
    int page = 1,
    CancelToken? cancelToken,
  }) => _run(() async {
    final res = await _dio.get<Map<String, dynamic>>(
      '/api/products',
      queryParameters: {
        if (search?.isNotEmpty ?? false) 'search': search,
        'categoryId': ?categoryId,
        'page': page,
        'pageSize': 20,
      },
      cancelToken: cancelToken,
    );
    final d = res.data!;
    return ProductPage(
      (d['items'] as List)
          .map((e) => Product.fromJson(e as Map<String, dynamic>))
          .toList(),
      (d['page'] as num).toInt(),
      (d['totalPages'] as num).toInt(),
    );
  });

  /// A15: sản phẩm do chính người gọi tạo (gồm cả bị từ chối).
  Future<ProductPage> mine({int page = 1}) => _run(() async {
    final res = await _dio.get<Map<String, dynamic>>(
      '/api/products/mine',
      queryParameters: {'page': page, 'pageSize': 50},
    );
    final d = res.data!;
    return ProductPage(
      (d['items'] as List)
          .map((e) => Product.fromJson(e as Map<String, dynamic>))
          .toList(),
      (d['page'] as num).toInt(),
      (d['totalPages'] as num).toInt(),
    );
  });

  Future<List<IdName>> named(String path) => _run(() async {
    final res = await _dio.get<Map<String, dynamic>>(path);
    return (res.data!['items'] as List)
        .map((e) => IdName.fromJson(e as Map<String, dynamic>))
        .toList();
  });

  Future<SaveResult> save(Map<String, dynamic> body, {int? id}) =>
      _run(() async {
        final res = id == null
            ? await _dio.post<Map<String, dynamic>>('/api/products', data: body)
            : await _dio.put<Map<String, dynamic>>(
                '/api/products/$id',
                data: body,
              );
        final d = res.data!;
        return SaveResult(
          Product.fromJson(d['product'] as Map<String, dynamic>),
          ((d['warnings'] as List?) ?? []).map((w) {
            final m = w as Map;
            return SaveWarning(
              (m['code'] as String?) ?? '',
              m['message'] as String,
              productId: (m['productId'] as num?)?.toInt(),
              hasBarcode: m['hasBarcode'] as bool?,
            );
          }).toList(),
        );
      });

  /// UC-31: tải ảnh (đã nén JPEG) lên sản phẩm đã lưu.
  Future<void> uploadImage(int id, Uint8List bytes) => _run(() async {
    await _dio.put<dynamic>(
      '/api/products/$id/image',
      data: FormData.fromMap({
        'file': MultipartFile.fromBytes(
          bytes,
          filename: 'photo.jpg',
          contentType: DioMediaType('image', 'jpeg'),
        ),
      }),
    );
  });

  Future<void> deleteImage(int id) =>
      _run(() => _dio.delete<dynamic>('/api/products/$id/image'));

  /// A16: gắn barcode vào sản phẩm chưa có mã (BR-05a).
  Future<Product> attachBarcode(int id, String barcode) => _run(() async {
    final res = await _dio.post<Map<String, dynamic>>(
      '/api/products/$id/barcode',
      data: {'barcode': barcode},
    );
    return Product.fromJson(res.data!);
  });
}

final productApiProvider = Provider<ProductApi>(
  (ref) => ProductApi(ref.watch(apiProvider)),
);

final categoriesProvider = FutureProvider.autoDispose<List<IdName>>(
  (ref) => ref.watch(productApiProvider).named('/api/categories'),
);

final unitsProvider = FutureProvider.autoDispose<List<IdName>>(
  (ref) => ref.watch(productApiProvider).named('/api/units'),
);

/// Quyền thêm/sửa sản phẩm: Admin hoặc Staff bật cờ; ưu tiên dữ liệu mới từ /api/me.
final canManageProductsProvider = Provider<bool>((ref) {
  final session = ref.watch(authProvider.select((s) => s.session?.user));
  final me = ref.watch(meProvider).value?.user;
  // Bỏ qua dữ liệu /api/me của phiên trước (BUG-027).
  final u = (me != null && me.id == session?.id) ? me : session;
  return u != null && (u.isAdmin || u.canManageProducts);
});

final isAdminProvider = Provider<bool>(
  (ref) =>
      ref.watch(authProvider.select((s) => s.session?.user.isAdmin ?? false)),
);

String formatVnd(num v) {
  final s = v.round().abs().toString();
  final buf = StringBuffer();
  for (var i = 0; i < s.length; i++) {
    if (i > 0 && (s.length - i) % 3 == 0) buf.write('.');
    buf.write(s[i]);
  }
  return '${v < 0 ? '-' : ''}$buf đ';
}
