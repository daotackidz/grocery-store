import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/core/theme.dart';
import 'package:grocery_mobile/features/products/product_info.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> item(int id, String status, {String? reason}) => {
  'id': id,
  'code': 'SP00000$id',
  'barcode': null,
  'name': 'SP $id',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 10,
  'trackStock': true,
  'version': 1,
  'approvalStatus': status,
  'rejectReason': reason,
};

Future<void> pumpMine(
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
      case '/api/products/mine':
        return json(200, {
          'items': [
            item(4, 'Pending'),
            item(5, 'Approved'),
            item(6, 'Rejected', reason: 'Sai giá'),
          ],
          'page': 1,
          'pageSize': 50,
          'totalItems': 3,
          'totalPages': 1,
        });
      case '/api/products':
        return json(200, {
          'items': [],
          'page': 1,
          'pageSize': 20,
          'totalItems': 0,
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
}

void main() {
  testWidgets('A15: 3 trạng thái đúng badge, dòng Rejected có lý do, lọc', (
    t,
  ) async {
    await pumpMine(t, role: 'Staff', canManage: true);
    await t.tap(find.byKey(const Key('chip_mine')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('badge_pending')), findsOneWidget);
    expect(find.byKey(const Key('badge_approved')), findsOneWidget);
    expect(find.byKey(const Key('badge_rejected')), findsOneWidget);
    expect(find.text('Bị từ chối: Sai giá'), findsOneWidget);

    await t.tap(find.byKey(const Key('mine_filter_Rejected')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('mine_row_6')), findsOneWidget);
    expect(find.byKey(const Key('mine_row_4')), findsNothing);
    expect(find.byKey(const Key('mine_row_5')), findsNothing);
  });

  testWidgets('Admin không thấy chip Tôi đã tạo', (t) async {
    await pumpMine(t, role: 'Admin', canManage: false);
    expect(find.byKey(const Key('chip_mine')), findsNothing);
  });

  testWidgets('Staff cờ tắt không thấy chip Tôi đã tạo', (t) async {
    await pumpMine(t, role: 'Staff', canManage: false);
    expect(find.byKey(const Key('chip_mine')), findsNothing);
  });

  testWidgets('ProductInfo: SP Pending có badge Chờ duyệt', (t) async {
    final p = Product.fromJson(item(4, 'Pending'));
    await t.pumpWidget(
      ProviderScope(
        child: MaterialApp(
          theme: buildAppTheme(),
          home: Scaffold(body: ProductInfo(product: p)),
        ),
      ),
    );
    expect(find.byKey(const Key('badge_pending')), findsOneWidget);
  });
}
