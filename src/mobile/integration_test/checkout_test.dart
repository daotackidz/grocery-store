import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:integration_test/integration_test.dart';
import '../test/support/fakes.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('A09/A10: thanh toán tiền mặt có tiền thừa rồi xóa giỏ', (
    t,
  ) async {
    final adapter = FakeAdapter((o) {
      if (o.path == '/api/auth/refresh') return json(200, authBody('a', 'r'));
      if (o.path == '/api/products/lookup') {
        return json(200, {
          'id': 1,
          'code': 'SP000001',
          'barcode': null,
          'name': 'Nước suối 500ml',
          'categoryId': 1,
          'categoryName': 'Đồ uống',
          'unitId': 1,
          'unitName': 'chai',
          'salePrice': 5000,
          'stockQty': 20,
          'trackStock': true,
          'version': 1,
        });
      }
      if (o.path == '/api/invoices') {
        return json(201, {
          'id': 9,
          'invoiceNo': 'HD20260101-0001',
          'paymentMethod': 'Cash',
          'totalAmount': 5000,
          'cashReceived': 20000,
          'changeAmount': 15000,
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

    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    await t.ensureVisible(find.byKey(const Key('add_to_cart')));
    await t.pump();
    await t.tap(find.byKey(const Key('add_to_cart')));
    await t.pumpAndSettle();
    await t.pump(const Duration(seconds: 2));
    await t.pumpAndSettle();

    await t.tap(find.byKey(const Key('cart_bar_open')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('cart_checkout')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('cash_short')), findsOneWidget);
    await t.tap(find.byKey(const Key('suggest_20000')));
    await t.pump();
    expect(find.text('Tiền thừa: 15.000 đ'), findsOneWidget);
    await t.tap(find.byKey(const Key('checkout_submit')));
    await t.pumpAndSettle();
    expect(find.text('Thanh toán thành công'), findsOneWidget);
    expect(find.text('HD20260101-0001'), findsOneWidget);
    await t.tap(find.byKey(const Key('success_new')));
    await t.pumpAndSettle();
    expect(find.text('1 món'), findsNothing);
  });
}
