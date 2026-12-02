import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/features/scan/scan_logic.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

const code = '8935009922225';

Map<String, dynamic> prod(int id, String name, {String? barcode, String? ap}) =>
    {
      'id': id,
      'code': 'SP00000$id',
      'barcode': barcode,
      'name': name,
      'categoryId': 1,
      'categoryName': 'Muc 1',
      'unitId': 1,
      'unitName': 'goi',
      'salePrice': 5000,
      'stockQty': 0,
      'trackStock': true,
      'version': 1,
      'approvalStatus': ap,
    };

Future<FakeAdapter> pumpApp(
  WidgetTester t,
  ResponseBody Function(RequestOptions) extra, {
  bool canManage = true,
  Map<String, Object> prefs = const {},
}) async {
  SharedPreferences.setMockInitialValues(prefs);
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r', canManage: canManage);
    switch (o.path) {
      case '/api/auth/refresh':
        return json(200, auth);
      case '/api/me':
        return json(200, {
          'user': auth['user'],
          'currentStoreId': 1,
          'lastStoreId': 1,
          'stores': [auth['store']],
        });
      case '/api/products/lookup':
        return json(404, {'code': 'NOT_FOUND', 'detail': 'Không tìm thấy'});
      case '/api/categories':
      case '/api/units':
        return json(200, {
          'items': [
            {'id': 1, 'name': 'Muc 1'},
          ],
        });
    }
    return extra(o);
  });
  final dio = Dio(BaseOptions(baseUrl: 'http://x'))
    ..httpClientAdapter = adapter;
  await t.pumpWidget(
    ProviderScope(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
        apiProvider.overrideWithValue(dio),
      ],
      child: const GroceryApp(),
    ),
  );
  await t.pumpAndSettle();
  await openSellMode(t);
  return adapter;
}

Future<void> scanUnknown(WidgetTester t) async {
  await t.tap(find.byKey(const Key('manual_entry')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('manual_code')), code);
  await t.tap(find.byKey(const Key('manual_find')));
  await t.pumpAndSettle();
}

Future<void> fillAndSave(WidgetTester t) async {
  await t.tap(find.byKey(const Key('create_product')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('f_name')), 'Banh gau');
  await t.enterText(find.byKey(const Key('f_price')), '5000');
  await t.tap(find.byKey(const Key('f_save')));
  await t.pumpAndSettle();
}

const lastPrefs = <String, Object>{
  'last_1_category': '1|Muc 1',
  'last_1_unit': '1|goi',
};

ResponseBody emptyList() => json(200, {
  'items': [],
  'page': 1,
  'pageSize': 20,
  'totalItems': 0,
  'totalPages': 1,
});

ResponseBody createOk(RequestOptions o, {String? ap}) {
  if (o.path == '/api/products' && o.method == 'GET') return emptyList();
  if (o.method == 'POST') {
    return json(201, {
      'product': prod(7, 'Banh gau', barcode: code, ap: ap),
      'warnings': [],
    });
  }
  return json(404, {});
}

ResponseBody attachApi(RequestOptions o, {bool conflict = false}) {
  if (o.path == '/api/products' && o.method == 'GET') {
    if (o.queryParameters['search'] == code) return emptyList();
    return json(200, {
      'items': [prod(1, 'Co ma', barcode: 'ABC12345'), prod(2, 'Chua ma')],
      'page': 1,
      'pageSize': 20,
      'totalItems': 2,
      'totalPages': 1,
    });
  }
  if (o.path == '/api/products/2/barcode') {
    return conflict
        ? json(409, {
            'code': 'PRODUCT_HAS_BARCODE',
            'detail': 'Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm.',
          })
        : json(200, prod(2, 'Chua ma', barcode: code));
  }
  return json(404, {});
}

void main() {
  test('mã mẫu EAN-13 hợp lệ làm barcode', () {
    expect(isValidBarcode(normalizeCode(code)), isTrue);
  });

  testWidgets('A12 nhanh: chỉ Tên + Giá, thêm vào giỏ ngay', (t) async {
    final a = await pumpApp(
      t,
      (o) => createOk(o, ap: 'Pending'),
      prefs: lastPrefs,
    );
    await scanUnknown(t);
    await t.tap(find.byKey(const Key('create_product')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('f_cost')), findsNothing);
    await t.enterText(find.byKey(const Key('f_name')), 'Banh gau');
    await t.enterText(find.byKey(const Key('f_price')), '5000');
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    final post = a.calls.firstWhere(
      (c) => c.method == 'POST' && c.path.startsWith('/api/products'),
    );
    expect((post.data as Map)['clientRequestId'], isNotNull);
    expect(find.text('Đã gửi chủ cửa hàng duyệt'), findsOneWidget);
    await t.tap(find.byKey(const Key('saved_add_cart')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('cart_bar_count')), findsOneWidget);
  });

  testWidgets('A12c: Quét tiếp về màn quét, quét được ngay', (t) async {
    await pumpApp(t, createOk, prefs: lastPrefs);
    await scanUnknown(t);
    await fillAndSave(t);
    await t.tap(find.byKey(const Key('saved_scan_next')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('manual_entry')), findsOneWidget);
    await scanUnknown(t);
    expect(find.byKey(const Key('create_product')), findsOneWidget);
  });

  testWidgets('A12: lần đầu chưa có danh mục/đơn vị thì bắt buộc chọn', (
    t,
  ) async {
    await pumpApp(t, createOk);
    await scanUnknown(t);
    await fillAndSave(t);
    expect(find.text('Vui lòng chọn danh mục.'), findsOneWidget);
  });

  testWidgets('A12: mất mạng giữ form, Thử lại cùng clientRequestId', (
    t,
  ) async {
    var n = 0;
    final a = await pumpApp(t, (o) {
      if (o.method == 'POST' && ++n == 1) {
        throw DioException(
          requestOptions: o,
          type: DioExceptionType.connectionError,
        );
      }
      return createOk(o);
    }, prefs: lastPrefs);
    await scanUnknown(t);
    await fillAndSave(t);
    expect(find.byKey(const Key('form_error')), findsOneWidget);
    expect(find.text('Thử lại'), findsOneWidget);
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    final posts = a.calls
        .where((c) => c.method == 'POST' && c.path.startsWith('/api/products'))
        .toList();
    expect(posts.length, 2);
    expect(
      (posts[0].data as Map)['clientRequestId'],
      (posts[1].data as Map)['clientRequestId'],
    );
    expect(find.byKey(const Key('saved_scan_next')), findsOneWidget);
  });

  testWidgets('A16: chỉ SP chưa có mã chạm được, xác nhận gửi 1 POST', (
    t,
  ) async {
    final a = await pumpApp(t, attachApi);
    await scanUnknown(t);
    await t.tap(find.byKey(const Key('attach_existing')));
    await t.pumpAndSettle();
    expect(find.text('Đã có mã vạch, sửa trong Sửa sản phẩm'), findsOneWidget);
    await t.tap(find.byKey(const Key('attach_item_1')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('attach_confirm')), findsNothing);
    await t.tap(find.byKey(const Key('attach_item_2')));
    await t.pumpAndSettle();
    expect(find.textContaining('Gắn mã $code vào Chua ma?'), findsOneWidget);
    await t.tap(find.byKey(const Key('attach_confirm')));
    await t.pumpAndSettle();
    expect(
      a.calls
          .where(
            (c) => c.method == 'POST' && c.path.startsWith('/api/products'),
          )
          .length,
      1,
    );
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
  });

  testWidgets('A16: 409 PRODUCT_HAS_BARCODE hiện thông báo API', (t) async {
    await pumpApp(t, (o) => attachApi(o, conflict: true));
    await scanUnknown(t);
    await t.tap(find.byKey(const Key('attach_existing')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('attach_item_2')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('attach_confirm')));
    await t.pumpAndSettle();
    expect(
      find.text('Sản phẩm đã có mã vạch, sửa trong Sửa sản phẩm.'),
      findsOneWidget,
    );
  });

  testWidgets('A16: Staff cờ tắt không thấy nút gắn', (t) async {
    await pumpApp(t, attachApi, canManage: false);
    await scanUnknown(t);
    expect(find.byKey(const Key('attach_existing')), findsNothing);
    expect(find.byKey(const Key('create_product')), findsNothing);
  });
}
