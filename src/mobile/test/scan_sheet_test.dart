import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:go_router/go_router.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/features/scan/scan_screen.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> prod() => {
  'id': 1,
  'code': 'SP000001',
  'barcode': null,
  'name': 'Nuoc suoi',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 100,
  'trackStock': true,
  'version': 1,
};

Future<void> pumpApp(
  WidgetTester t, {
  bool canManage = false,
  bool sellMode = true,
}) async {
  SharedPreferences.setMockInitialValues({});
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
        return json(200, prod());
      case '/api/products':
        if (o.method == 'POST') {
          return json(409, {
            'code': 'BARCODE_DUPLICATED',
            'detail': 'Mã vạch đã được dùng cho sản phẩm X',
          });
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
  if (sellMode) await openSellMode(t);
}

Future<void> openResult(WidgetTester t) async {
  await t.tap(find.byKey(const Key('manual_entry')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
  await t.tap(find.byKey(const Key('manual_find')));
  await t.pumpAndSettle();
  expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
}

void main() {
  testWidgets('mặc định mở tab Sản phẩm; màn quét mặc định Tra giá', (t) async {
    await pumpApp(t, sellMode: false);
    expect(find.byKey(const Key('product_search')), findsOneWidget);
    expect(
      t.getCenter(find.byKey(const Key('nav_products'))).dx,
      lessThan(t.getCenter(find.byKey(const Key('nav_sell'))).dx),
    );
    await t.tap(find.byKey(const Key('nav_sell')));
    await t.pumpAndSettle();
    expect(
      t
          .widget<SegmentedButton<bool>>(find.byKey(const Key('mode_toggle')))
          .selected,
      {false},
    );
    expect(find.byKey(const Key('cart_bar')), findsNothing);
    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('add_to_cart')), findsNothing);
  });

  testWidgets('A07: Back hệ thống đóng thẻ, vẫn ở tab Bán hàng', (t) async {
    await pumpApp(t);
    await openResult(t);
    final handled = await t.binding.handlePopRoute();
    await t.pumpAndSettle();
    expect(handled, isTrue);
    expect(find.byKey(const Key('add_to_cart')), findsNothing);
    expect(find.byKey(const Key('manual_entry')), findsOneWidget);
  });

  testWidgets('A07: đổi tab thì đóng thẻ', (t) async {
    await pumpApp(t);
    await openResult(t);
    final router = GoRouter.of(t.element(find.byType(ScanScreen)));
    router.go('/products');
    await t.pumpAndSettle();
    router.go('/sell');
    await t.pumpAndSettle();
    expect(find.byKey(const Key('add_to_cart')), findsNothing);
    expect(find.byKey(const Key('manual_entry')), findsOneWidget);
  });

  testWidgets('A12: sửa ô barcode thì xóa lỗi trùng barcode', (t) async {
    await pumpApp(t, canManage: true);
    await t.tap(find.byKey(const Key('nav_products')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('fab_add')));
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
    await t.enterText(find.byKey(const Key('f_barcode')), 'ABC12345');
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(find.textContaining('Mã vạch đã được dùng'), findsOneWidget);

    await t.enterText(find.byKey(const Key('f_barcode')), 'ABC123456');
    await t.pump();
    expect(find.textContaining('Mã vạch đã được dùng'), findsNothing);
  });
}
