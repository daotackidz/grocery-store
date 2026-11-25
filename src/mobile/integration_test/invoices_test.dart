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

  testWidgets('A13/A13b: danh sách hóa đơn trong ngày và chi tiết chỉ xem', (
    t,
  ) async {
    final inv = {
      'id': 1,
      'invoiceNo': 'HD20260101-0001',
      'sellerName': 'A',
      'paymentMethod': 'Transfer',
      'totalAmount': 25000,
      'cashReceived': 25000,
      'changeAmount': 0,
      'status': 'Completed',
      'createdAt': '2026-01-01T03:30:00Z',
    };
    final adapter = FakeAdapter((o) {
      if (o.path == '/api/auth/refresh') return json(200, authBody('a', 'r'));
      if (o.path == '/api/invoices') {
        return json(200, {
          'items': [inv],
          'page': 1,
          'pageSize': 20,
          'totalItems': 1,
          'totalPages': 1,
          'completedTotal': 25000,
        });
      }
      if (o.path == '/api/invoices/1') {
        return json(200, {
          ...inv,
          'items': [
            {
              'productName': 'Nước suối 500ml',
              'unitName': 'chai',
              'unitPrice': 5000,
              'quantity': 5,
              'lineTotal': 25000,
            },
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

    await t.tap(find.byKey(const Key('nav_invoices')));
    await t.pumpAndSettle();
    expect(find.text('HD20260101-0001'), findsOneWidget);
    expect(find.text('10:30'), findsOneWidget);
    await t.tap(find.byKey(const Key('invoice_1')));
    await t.pumpAndSettle();
    expect(find.text('Nước suối 500ml'), findsOneWidget);
    expect(find.byKey(const Key('detail_total')), findsOneWidget);
    expect(find.textContaining('Hủy'), findsNothing);
  });
}
