import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:grocery_mobile/features/products/product_form_screen.dart';

import 'image_fix020_test.dart';
import 'support/fakes.dart';

void main() {
  late Directory dir;
  final oldRoot = photoTempRoot;
  setUp(() {
    dir = Directory.systemTemp.createTempSync('fix036');
    photoTempRoot = dir;
  });
  tearDown(() {
    photoTempRoot = oldRoot;
    dir.deleteSync(recursive: true);
  });

  String tmp(String name) {
    final f = File('${dir.path}/$name')..createSync(recursive: true);
    f.writeAsBytesSync(png);
    return f.path;
  }

  Future<void> pickAndSave(WidgetTester t) async {
    await openForm(t);
    await fillForm(t);
    await t.ensureVisible(find.byKey(const Key('img_gallery')));
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    for (var i = 0; i < 10; i++) {
      await t.pump(const Duration(milliseconds: 10));
    }
  }

  ResponseBody Function(RequestOptions) api({
    required ResponseBody Function() put,
  }) => (o) {
    if (o.path == '/api/products' && o.method == 'GET') return emptyList();
    if (o.path == '/api/products' && o.method == 'POST') {
      return json(201, {'product': prod(1), 'warnings': []});
    }
    if (o.path == '/api/products/1/image') return put();
    return json(404, {'code': 'NOT_FOUND'});
  };

  ResponseBody ok() => json(200, {'imageUrl': '/i', 'thumbUrl': '/t'});
  Stream<Uint8List> slow() => Stream.fromFuture(
    Future.delayed(
      const Duration(seconds: 1),
      () =>
          Uint8List.fromList(utf8.encode('{"imageUrl":"/i","thumbUrl":"/t"}')),
    ),
  );

  ResponseBody fail() => json(503, {'code': 'IMAGE_STORAGE_UNAVAILABLE'});

  testWidgets('PUT treo -> chỉ báo; 200 -> mất; tệp bị xóa', (t) async {
    final path = tmp('a.png');
    await pumpApp(
      t,
      api(
        put: () => ResponseBody(
          slow(),
          200,
          headers: {
            Headers.contentTypeHeader: ['application/json'],
          },
        ),
      ),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    expect(find.byKey(const Key('saved_code')), findsOneWidget);
    expect(find.byKey(const Key('img_uploading')), findsOneWidget);
    expect(find.text('Đang tải ảnh'), findsOneWidget);
    expect(find.byType(CircularProgressIndicator), findsOneWidget);
    expect(File(path).existsSync(), isTrue);
    await t.pump(const Duration(seconds: 2));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('img_uploading')), findsNothing);
    expect(find.byKey(const Key('img_upload_error')), findsNothing);
    expect(File(path).existsSync(), isFalse);
  });

  testWidgets('503 -> Thử lại, bấm lại có chỉ báo và đúng 1 PUT mới', (
    t,
  ) async {
    final path = tmp('b.png');
    var good = false;
    final a = await pumpApp(
      t,
      api(put: () => good ? ok() : fail()),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    await t.pumpAndSettle();
    expect(find.text('Chưa tải được ảnh'), findsOneWidget);
    expect(count(a, 'PUT', '/api/products/1/image'), 1);
    expect(File(path).existsSync(), isTrue);
    good = true;
    await t.tap(find.byKey(const Key('img_retry')));
    await t.pump();
    expect(find.byKey(const Key('img_uploading')), findsOneWidget);
    await t.pumpAndSettle();
    expect(count(a, 'PUT', '/api/products/1/image'), 2);
    expect(find.byKey(const Key('img_uploading')), findsNothing);
    expect(File(path).existsSync(), isFalse);
  });

  testWidgets('chọn ảnh khác -> tệp cũ bị xóa; Xóa ảnh -> tệp bị xóa', (
    t,
  ) async {
    final p1 = tmp('c1.png'), p2 = tmp('c2.png');
    await pumpApp(
      t,
      api(put: ok),
      photo: FakePhoto(bytes: png, paths: [p1, p2]),
    );
    await openForm(t);
    await t.ensureVisible(find.byKey(const Key('img_gallery')));
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    expect(File(p1).existsSync(), isTrue);
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    expect(File(p1).existsSync(), isFalse);
    expect(File(p2).existsSync(), isTrue);
    await t.tap(find.byKey(const Key('img_remove')));
    await t.pumpAndSettle();
    expect(File(p2).existsSync(), isFalse);
  });

  testWidgets('503 rồi rời màn -> tệp bị xóa', (t) async {
    final path = tmp('d.png');
    await pumpApp(
      t,
      api(put: fail),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    await t.pumpAndSettle();
    expect(File(path).existsSync(), isTrue);
    await t.tap(find.byKey(const Key('saved_done')));
    await t.pumpAndSettle();
    expect(File(path).existsSync(), isFalse);
  });

  testWidgets('rời màn khi PUT còn treo -> không lỗi', (t) async {
    final path = tmp('e.png');
    await pumpApp(
      t,
      api(
        put: () => ResponseBody(
          slow(),
          200,
          headers: {
            Headers.contentTypeHeader: ['application/json'],
          },
        ),
      ),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    expect(find.byKey(const Key('img_uploading')), findsOneWidget);
    await t.tap(find.byKey(const Key('saved_done')));
    await t.pumpAndSettle();
    await t.pump(const Duration(seconds: 2));
    expect(t.takeException(), isNull);
    expect(File(path).existsSync(), isFalse);
  });

  testWidgets('tệp gốc trong <tmp>/<uuid>: PUT 200 xóa cả thư mục', (t) async {
    final path = tmp('u1/a.jpg');
    await pumpApp(
      t,
      api(put: ok),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    await t.pumpAndSettle();
    expect(File(path).existsSync(), isFalse);
    expect(Directory('${dir.path}/u1').existsSync(), isFalse);
    expect(dir.existsSync(), isTrue);
  });

  testWidgets('thay ảnh và rời màn khi 503 xóa thư mục <uuid>', (t) async {
    final p1 = tmp('u2/a.jpg'), p2 = tmp('u3/b.jpg');
    await pumpApp(
      t,
      api(put: fail),
      photo: FakePhoto(bytes: png, paths: [p1, p2]),
    );
    await openForm(t);
    await fillForm(t);
    await t.ensureVisible(find.byKey(const Key('img_gallery')));
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    expect(Directory('${dir.path}/u2').existsSync(), isFalse);
    expect(Directory('${dir.path}/u3').existsSync(), isTrue);
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('saved_done')));
    await t.pumpAndSettle();
    expect(Directory('${dir.path}/u3').existsSync(), isFalse);
    expect(dir.existsSync(), isTrue);
  });

  testWidgets('tệp trực tiếp ở <tmp> chỉ xóa tệp', (t) async {
    final path = tmp('z.png');
    await pumpApp(
      t,
      api(put: ok),
      photo: FakePhoto(bytes: png, paths: [path]),
    );
    await pickAndSave(t);
    await t.pumpAndSettle();
    expect(File(path).existsSync(), isFalse);
    expect(dir.existsSync(), isTrue);
  });
}
