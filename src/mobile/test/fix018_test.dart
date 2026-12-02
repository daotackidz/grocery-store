import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'scan_sheet_test.dart' show prod;
import 'support/fakes.dart';

Future<void> pumpApp(WidgetTester t, {required bool Function() found}) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r', canManage: true);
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
        return found() ? json(200, prod()) : json(404, {'code': 'NOT_FOUND'});
      case '/api/products':
        if (o.method == 'POST') {
          return json(201, {'product': prod(), 'warnings': []});
        }
        return json(200, {
          'items': [],
          'page': 1,
          'pageSize': 20,
          'totalItems': 0,
          'totalPages': 1,
        });
      case '/api/categories':
      case '/api/units':
        return json(200, {
          'items': [
            {'id': 1, 'name': 'Muc 1'},
          ],
        });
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
  await openSellMode(t);
}

Future<void> manual(WidgetTester t, String code) async {
  await t.tap(find.byKey(const Key('manual_entry')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('manual_code')), code);
  await t.tap(find.byKey(const Key('manual_find')));
  await t.pumpAndSettle();
}

void main() {
  testWidgets(
    'BUG-021/024c: Nhập mã lạ -> Tạo -> Lưu -> Quét tiếp -> Nhập mã',
    (t) async {
      var found = false;
      await pumpApp(t, found: () => found);
      await manual(t, 'ABC12345');
      await t.tap(find.byKey(const Key('create_product')));
      await t.pumpAndSettle();
      await t.enterText(find.byKey(const Key('f_name')), 'SP moi');
      await t.tap(find.byKey(const Key('pick_category')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('category_1')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('pick_unit')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('unit_1')));
      await t.pumpAndSettle();
      await t.enterText(find.byKey(const Key('f_price')), '1000');
      await t.ensureVisible(find.byKey(const Key('f_save')));
      await t.tap(find.byKey(const Key('f_save')));
      await t.pumpAndSettle();
      found = true;
      await t.tap(find.text('Quét tiếp'));
      await t.pumpAndSettle();
      await manual(t, 'SP000001');
      expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
    },
  );

  testWidgets('BUG-024a: lỗi Vui lòng tự mất khi ô hợp lệ', (t) async {
    await pumpApp(t, found: () => false);
    await t.tap(find.byKey(const Key('nav_products')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('fab_add')));
    await t.pumpAndSettle();
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(find.text('Vui lòng nhập tên sản phẩm.'), findsOneWidget);
    await t.enterText(find.byKey(const Key('f_name')), 'A');
    await t.pump();
    expect(find.text('Vui lòng nhập tên sản phẩm.'), findsNothing);
    expect(find.text('Vui lòng chọn danh mục.'), findsOneWidget);
  });

  testWidgets('BUG-024b: A05 không có kết quả -> Không tìm thấy + Tạo', (
    t,
  ) async {
    await pumpApp(t, found: () => false);
    await t.tap(find.byKey(const Key('nav_products')));
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('product_search')), 'zzz');
    await t.pump(const Duration(seconds: 1));
    await t.pumpAndSettle();
    expect(find.text('Không tìm thấy sản phẩm'), findsOneWidget);
    expect(find.byKey(const Key('create_product')), findsOneWidget);
  });
}
