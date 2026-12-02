import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/core/theme.dart';
import 'package:grocery_mobile/features/offline/catalog_store.dart';
import 'package:grocery_mobile/features/offline/offline_lookup.dart';
import 'package:grocery_mobile/features/products/product_info.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> prod({String? expiry, bool withKey = true}) => {
  'id': 7,
  'code': 'SP000007',
  'barcode': null,
  'name': 'Nuoc suoi',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 10,
  'trackStock': true,
  'version': 1,
  if (withKey) 'expiryDate': expiry,
};

Future<void> pumpInfo(WidgetTester t, Product p, {bool offline = false}) =>
    t.pumpWidget(
      ProviderScope(
        child: MaterialApp(
          theme: buildAppTheme(),
          home: Scaffold(
            body: ProductInfo(product: p, offline: offline),
          ),
        ),
      ),
    );

Future<FakeAdapter> pumpEdit(WidgetTester t, String? expiry) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r', role: 'Admin');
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
      case '/api/products':
        return json(200, {
          'items': [prod(expiry: expiry)],
          'page': 1,
          'pageSize': 20,
          'totalItems': 1,
          'totalPages': 1,
        });
      case '/api/products/7':
        return json(200, {'product': prod(expiry: expiry), 'warnings': []});
      case '/api/categories':
      case '/api/units':
        return json(200, {'items': []});
    }
    return json(404, {'code': 'NOT_FOUND'});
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
  await t.tap(find.byKey(const Key('nav_products')));
  await t.pumpAndSettle();
  return adapter;
}

Future<void> openEdit(WidgetTester t) async {
  await t.tap(find.byKey(const Key('product_row_7')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('edit_product')));
  await t.pumpAndSettle();
}

Map<String, dynamic> putBody(FakeAdapter a) =>
    a.calls.lastWhere((c) => c.method == 'PUT').data as Map<String, dynamic>;

void main() {
  test('formatExpiry đổi yyyy-MM-dd sang dd/MM/yyyy, null giữ null', () {
    expect(formatExpiry('2026-12-01'), '01/12/2026');
    expect(formatExpiry(null), isNull);
  });

  test('catalog cũ thiếu expiryDate đọc được là null; có thì giữ qua JSON', () {
    final old = CatalogItem.fromJson({
      'id': 1,
      'code': 'SP1',
      'name': 'A',
      'salePrice': 1000,
    });
    expect(old.expiryDate, isNull);
    final j = CatalogItem.fromJson({...old.toJson(), 'expiryDate': '2026-12-01'});
    expect(CatalogItem.fromJson(j.toJson()).expiryDate, '2026-12-01');
    expect(offlineProduct(j).expiryDate, '2026-12-01');
    expect(offlineProduct(old).expiryDate, isNull);
  });

  testWidgets('A07: có hạn hiện "HSD: 01/12/2026", không hạn thì không có dòng', (
    t,
  ) async {
    await pumpInfo(t, Product.fromJson(prod(expiry: '2026-12-01')));
    expect(find.text('HSD: 01/12/2026'), findsOneWidget);
    await pumpInfo(t, Product.fromJson(prod()));
    expect(find.byKey(const Key('product_expiry')), findsNothing);
    await pumpInfo(t, Product.fromJson(prod(withKey: false)));
    expect(find.byKey(const Key('product_expiry')), findsNothing);
  });

  testWidgets('Offline: thẻ từ catalog có hạn hiện đúng ngày', (t) async {
    const i = CatalogItem(
      id: 1,
      code: 'SP1',
      name: 'A',
      unitId: 1,
      unitName: 'cai',
      salePrice: 1000,
      expiryDate: '2026-12-01',
    );
    await pumpInfo(t, offlineProduct(i), offline: true);
    expect(find.text('HSD: 01/12/2026'), findsOneWidget);
  });

  testWidgets('A11/A11b: danh sách và chi tiết hiện hạn', (t) async {
    await pumpEdit(t, '2026-12-01');
    expect(find.textContaining('HSD 01/12/2026'), findsOneWidget);
    await t.tap(find.byKey(const Key('product_row_7')));
    await t.pumpAndSettle();
    expect(find.text('Hạn sử dụng: 01/12/2026'), findsOneWidget);
  });

  testWidgets('A12: sửa không đụng ô hạn vẫn gửi hạn hiện có', (t) async {
    final a = await pumpEdit(t, '2026-12-01');
    await openEdit(t);
    expect(find.text('01/12/2026'), findsOneWidget);
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(putBody(a)['expiryDate'], '2026-12-01');
  });

  testWidgets('A12: chọn ngày gửi yyyy-MM-dd, "Xóa hạn" gửi null', (t) async {
    final a = await pumpEdit(t, '2026-12-01');
    await openEdit(t);
    await t.ensureVisible(find.byKey(const Key('f_expiry')));
    await t.tap(find.byKey(const Key('f_expiry')));
    await t.pumpAndSettle();
    await t.tap(find.text('15'));
    await t.tap(find.text('OK'));
    await t.pumpAndSettle();
    expect(find.text('15/12/2026'), findsOneWidget);
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(putBody(a)['expiryDate'], '2026-12-15');
  });

  testWidgets('A12: Xóa hạn gửi null', (t) async {
    final a = await pumpEdit(t, '2026-12-01');
    await openEdit(t);
    await t.ensureVisible(find.byKey(const Key('f_expiry_clear')));
    await t.tap(find.byKey(const Key('f_expiry_clear')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('f_expiry_clear')), findsNothing);
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    final b = putBody(a);
    expect(b.containsKey('expiryDate'), isTrue);
    expect(b['expiryDate'], isNull);
  });
}
