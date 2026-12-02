import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'cart_flow_test.dart' show prod, addItem;
import 'support/fakes.dart';

Map<String, dynamic> invoice(num total, num cash) => {
  'id': 9,
  'invoiceNo': 'HD20260101-0001',
  'paymentMethod': 'Cash',
  'totalAmount': total,
  'cashReceived': cash,
  'changeAmount': cash - total,
};

Future<FakeAdapter> pumpWith(
  WidgetTester t,
  ResponseBody Function(int call) onInvoice,
) async {
  SharedPreferences.setMockInitialValues({});
  var n = 0;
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
      case '/api/products/lookup':
        return json(200, prod());
      case '/api/invoices':
        return onInvoice(++n);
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
  await addItem(t);
  await t.tap(find.byKey(const Key('cart_bar_open')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('cart_checkout')));
  await t.pumpAndSettle();
  return adapter;
}

Future<void> submitTransfer(WidgetTester t) async {
  await t.tap(find.byKey(const Key('pay_transfer')));
  await t.pump();
  await t.tap(find.byKey(const Key('checkout_submit')));
  await t.pumpAndSettle();
}

void main() {
  testWidgets('tien mat: tien thua, thanh cong, xoa gio', (t) async {
    final a = await pumpWith(t, (_) => json(201, invoice(5000, 20000)));
    expect(find.byKey(const Key('checkout_total')), findsOneWidget);
    expect(find.byKey(const Key('cash_short')), findsOneWidget);
    expect(
      t
          .widget<FilledButton>(find.byKey(const Key('checkout_submit')))
          .onPressed,
      isNull,
    );
    await t.tap(find.byKey(const Key('suggest_20000')));
    await t.pump();
    expect(find.text('Tiền thừa: 15.000 đ'), findsOneWidget);
    await t.tap(find.byKey(const Key('checkout_submit')));
    await t.pumpAndSettle();
    expect(find.text('Thanh toán thành công'), findsOneWidget);
    expect(find.byKey(const Key('success_change')), findsOneWidget);
    final body = a.calls.last.data as Map;
    expect(body['paymentMethod'], 'Cash');
    expect(body['cashReceived'], 20000);
    await t.tap(find.byKey(const Key('success_new')));
    await t.pumpAndSettle();
    expect(find.text('1 món'), findsNothing);
  });

  testWidgets('loi mang: thu lai giu cung clientRequestId', (t) async {
    final a = await pumpWith(
      t,
      (n) => n == 1
          ? json(500, {'code': 'SERVER_ERROR'})
          : json(201, invoice(5000, 5000)),
    );
    await submitTransfer(t);
    expect(find.byKey(const Key('checkout_error')), findsOneWidget);
    await t.tap(find.byKey(const Key('checkout_retry')));
    await t.pumpAndSettle();
    final ids = a.calls
        .where((c) => c.path == '/api/invoices')
        .map((c) => (c.data as Map)['clientRequestId'])
        .toList();
    expect(ids.length, 2);
    expect(ids[0], ids[1]);
    expect(find.text('Thanh toán thành công'), findsOneWidget);
  });

  testWidgets('mon da xoa: bao va bo khoi gio', (t) async {
    await pumpWith(
      t,
      (_) => json(422, {
        'code': 'PRODUCT_UNAVAILABLE',
        'errors': {
          'productId': ['1'],
        },
      }),
    );
    await submitTransfer(t);
    expect(find.text('Có món không còn bán'), findsOneWidget);
    await t.tap(find.byKey(const Key('checkout_dialog_ok')));
    await t.pumpAndSettle();
    // BUG-032: giỏ trống thì rời màn Thanh toán.
    expect(find.byKey(const Key('checkout_total')), findsNothing);
    expect(find.byKey(const Key('checkout_cart_empty')), findsOneWidget);
  });

  ResponseBody priceChanged() => json(409, {
    'code': 'PRICE_CHANGED',
    'details': {
      'priceChanges': [
        {'productId': 1, 'oldPrice': 5000, 'newPrice': 6000},
      ],
    },
  });

  int posts(FakeAdapter a) =>
      a.calls.where((c) => c.path == '/api/invoices').length;

  testWidgets('FIX-014: Khong dong y giu gia cu, khong POST them', (t) async {
    final a = await pumpWith(t, (_) => priceChanged());
    await submitTransfer(t);
    await t.tap(find.byKey(const Key('checkout_dialog_decline')));
    await t.pumpAndSettle();
    expect(find.text('5.000 đ'), findsOneWidget);
    expect(find.byKey(const Key('checkout_submit')), findsOneWidget);
    expect(posts(a), 1);
  });

  testWidgets('FIX-014: Back = Khong dong y', (t) async {
    final a = await pumpWith(t, (_) => priceChanged());
    await submitTransfer(t);
    await t.binding.handlePopRoute();
    await t.pumpAndSettle();
    expect(find.byKey(const Key('checkout_dialog')), findsNothing);
    expect(find.text('5.000 đ'), findsOneWidget);
    expect(posts(a), 1);
  });

  testWidgets('FIX-014: Xac nhan gia moi gui dung 1 POST nua', (t) async {
    final a = await pumpWith(
      t,
      (n) => n == 1 ? priceChanged() : json(201, invoice(6000, 6000)),
    );
    await submitTransfer(t);
    await t.tap(find.byKey(const Key('checkout_dialog_ok')));
    await t.pumpAndSettle();
    expect(posts(a), 2);
    expect((a.calls.last.data as Map)['items'].toString(), contains('6000'));
    expect(find.text('Thanh toán thành công'), findsOneWidget);
  });

  testWidgets(
    'BUG-023: xac nhan gia moi khi tien khach < tong moi thi khong POST',
    (t) async {
      final a = await pumpWith(t, (_) => priceChanged());
      await t.enterText(find.byKey(const Key('cash_received')), '5000');
      await t.pump();
      await t.tap(find.byKey(const Key('checkout_submit')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('checkout_dialog_ok')));
      await t.pumpAndSettle();
      expect(posts(a), 1);
      expect(find.byKey(const Key('cash_short')), findsOneWidget);
      expect(
        t
            .widget<FilledButton>(find.byKey(const Key('checkout_submit')))
            .onPressed,
        isNull,
      );
    },
  );

  for (final w in [360.0, 411.0]) {
    testWidgets('FIX-014: A10 can giua o $w dp', (t) async {
      addTearDown(t.view.reset);
      await pumpWith(t, (_) => json(201, invoice(5000, 5000)));
      t.view.physicalSize = Size(w * 3, 800 * 3);
      t.view.devicePixelRatio = 3;
      await t.pumpAndSettle();
      await submitTransfer(t);
      final c = t.getCenter(find.text('Thanh toán thành công'));
      expect((c.dx - w / 2).abs(), lessThanOrEqualTo(1));
    });
  }
}
