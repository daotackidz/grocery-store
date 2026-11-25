import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/features/invoices/invoices_screen.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> row(int id, String status) => {
  'id': id,
  'invoiceNo': 'HD20260101-000$id',
  'sellerName': 'A',
  'paymentMethod': 'Cash',
  'totalAmount': 25000,
  'status': status,
  'createdAt': '2026-01-01T03:30:00Z',
};

Future<void> pumpInvoices(
  WidgetTester t,
  List<Map<String, dynamic>> rows,
) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r');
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
      case '/api/invoices':
        return json(200, {
          'items': rows,
          'page': 1,
          'pageSize': 20,
          'totalItems': rows.length,
          'totalPages': 1,
          'completedTotal': 0,
        });
      case '/api/invoices/1':
        return json(200, {
          ...row(1, 'Cancelled'),
          'cashReceived': 30000,
          'changeAmount': 5000,
          'cancelReason': 'Nhầm món',
          'items': [
            {
              'productName': 'Nước suối',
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
}

void main() {
  test('gio Viet Nam tu UTC', () {
    expect(formatVnTime('2026-01-01T17:30:00Z'), '00:30');
  });

  testWidgets('danh sach co gio VN, trang thai, mo chi tiet chi xem', (
    t,
  ) async {
    await pumpInvoices(t, [row(1, 'Cancelled'), row(2, 'Completed')]);
    expect(find.text('HD20260101-0001'), findsOneWidget);
    expect(find.text('10:30'), findsNWidgets(2));
    expect(find.text('Đã hủy'), findsOneWidget);
    expect(find.text('Hoàn tất'), findsOneWidget);
    await t.tap(find.byKey(const Key('invoice_1')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('detail_total')), findsOneWidget);
    expect(find.text('Nước suối'), findsOneWidget);
    expect(find.textContaining('Nhầm món'), findsOneWidget);
    expect(find.textContaining('Hủy hóa đơn'), findsNothing);
    expect(find.byType(FilledButton), findsNothing);
  });

  testWidgets('rong: Hom nay chua co hoa don', (t) async {
    await pumpInvoices(t, []);
    expect(find.text('Hôm nay chưa có hóa đơn'), findsOneWidget);
  });
}
