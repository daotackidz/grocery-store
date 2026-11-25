import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'quick_create_test.dart' hide main;
import 'support/fakes.dart';

ResponseBody dupApi(
  RequestOptions o, {
  String? barcode,
  bool searchFails = false,
}) {
  if (o.path == '/api/products' && o.method == 'GET') {
    if (o.queryParameters['search'] == code) return emptyList();
    if (searchFails) return json(500, {'detail': 'x'});
    return json(200, {
      'items': [prod(3, 'BÁNH GẤU', barcode: barcode)],
      'page': 1,
      'pageSize': 20,
      'totalItems': 1,
      'totalPages': 1,
    });
  }
  if (o.path == '/api/products/3/barcode') {
    return json(200, prod(3, 'BÁNH GẤU', barcode: code));
  }
  return createOk(o);
}

int posts(FakeAdapter a, String path) =>
    a.calls.where((c) => c.method == 'POST' && c.path == path).length;

void main() {
  testWidgets('trùng tên + đơn vị: Gắn mã vào SP đó, không tạo mới', (t) async {
    final a = await pumpApp(t, dupApi, prefs: lastPrefs);
    await scanUnknown(t);
    await fillAndSave(t);
    expect(find.text('Đã có sản phẩm BÁNH GẤU (SP000003)'), findsOneWidget);
    expect(find.byKey(const Key('dup_info')), findsOneWidget);
    expect(find.textContaining('Giá 5.000 đ'), findsOneWidget);
    expect(find.textContaining('chưa có mã vạch'), findsOneWidget);
    await t.tap(find.byKey(const Key('dup_attach')));
    await t.pumpAndSettle();
    expect(posts(a, '/api/products/3/barcode'), 1);
    expect(posts(a, '/api/products'), 0);
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
  });

  testWidgets(
    'trùng tên: SP kia đã có barcode thì không có nút Gắn; Vẫn tạo mới',
    (t) async {
      final a = await pumpApp(
        t,
        (o) => dupApi(o, barcode: 'ABC12345'),
        prefs: lastPrefs,
      );
      await scanUnknown(t);
      await fillAndSave(t);
      expect(find.byKey(const Key('dup_attach')), findsNothing);
      await t.tap(find.byKey(const Key('dup_create')));
      await t.pumpAndSettle();
      expect(posts(a, '/api/products'), 1);
    },
  );

  testWidgets('trùng tên: Hủy không gọi POST; lỗi search thì lưu bình thường', (
    t,
  ) async {
    final a = await pumpApp(t, dupApi, prefs: lastPrefs);
    await scanUnknown(t);
    await fillAndSave(t);
    await t.tap(find.byKey(const Key('dup_cancel')));
    await t.pumpAndSettle();
    expect(posts(a, '/api/products'), 0);
    expect(find.byKey(const Key('f_save')), findsOneWidget);
  });

  testWidgets('lỗi search: bỏ qua kiểm tra, lưu bình thường', (t) async {
    final a = await pumpApp(
      t,
      (o) => dupApi(o, searchFails: true),
      prefs: lastPrefs,
    );
    await scanUnknown(t);
    await fillAndSave(t);
    expect(posts(a, '/api/products'), 1);
    expect(find.byKey(const Key('saved_scan_next')), findsOneWidget);
  });
}
