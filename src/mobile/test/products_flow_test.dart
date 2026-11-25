import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> product({bool admin = false}) => {
  'id': 7,
  'code': 'SP000007',
  'barcode': null,
  'name': 'Nuoc suoi',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  if (admin) 'costPrice': 3000,
  'stockQty': 10,
  'trackStock': true,
  'version': 1,
};

Future<void> pumpProducts(
  WidgetTester tester, {
  required String role,
  required bool canManage,
}) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r', role: role, canManage: canManage);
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
          'items': [product(admin: role == 'Admin')],
          'page': 1,
          'pageSize': 20,
          'totalItems': 1,
          'totalPages': 1,
        });
      case '/api/categories':
        return json(200, {'items': []});
    }
    return json(404, {'code': 'NOT_FOUND'});
  });
  final dio = Dio(BaseOptions(baseUrl: 'http://x'))
    ..httpClientAdapter = adapter;
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
        apiProvider.overrideWithValue(dio),
      ],
      child: const GroceryApp(),
    ),
  );
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('nav_products')));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('product_row_7')));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('Staff cờ tắt: không thấy nút Thêm/Sửa, không thấy giá nhập', (
    t,
  ) async {
    await pumpProducts(t, role: 'Staff', canManage: false);
    expect(find.byKey(const Key('fab_add')), findsNothing);
    expect(find.byKey(const Key('edit_product')), findsNothing);
    expect(find.byKey(const Key('product_cost')), findsNothing);
    expect(find.text('5.000 đ'), findsWidgets);
  });

  testWidgets('Staff cờ bật: thấy nút Thêm và Sửa, vẫn không thấy giá nhập', (
    t,
  ) async {
    await pumpProducts(t, role: 'Staff', canManage: true);
    expect(find.byKey(const Key('fab_add')), findsOneWidget);
    expect(find.byKey(const Key('edit_product')), findsOneWidget);
    expect(find.byKey(const Key('product_cost')), findsNothing);
  });

  testWidgets('Admin: thấy nút Thêm, Sửa và giá nhập', (t) async {
    await pumpProducts(t, role: 'Admin', canManage: false);
    expect(find.byKey(const Key('fab_add')), findsOneWidget);
    expect(find.byKey(const Key('edit_product')), findsOneWidget);
    expect(find.byKey(const Key('product_cost')), findsOneWidget);
  });
}
