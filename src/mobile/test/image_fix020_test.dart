import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/api_client.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/features/products/image_compress.dart';
import 'package:grocery_mobile/features/products/photo_source.dart';
import 'package:grocery_mobile/features/products/product_api.dart';
import 'package:grocery_mobile/features/products/product_image.dart';
import 'package:grocery_mobile/main.dart';
import 'package:image/image.dart' as img;
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

class FakePhoto implements PhotoSource {
  FakePhoto({this.bytes, this.denied = false, this.paths = const []});
  final Uint8List? bytes;
  final List<String> paths;
  var _n = 0;
  final bool denied;
  @override
  Future<PickedPhoto?> pick({required bool camera}) async {
    if (denied) throw PhotoPermissionDenied();
    if (bytes == null) return null;
    return PickedPhoto(bytes!, path: _n < paths.length ? paths[_n++] : null);
  }

  @override
  Future<void> openSettings() async {}
}

final Uint8List png = Uint8List.fromList(
  img.encodePng(img.Image(width: 4, height: 4)),
);

Map<String, dynamic> prod(int id, {String? thumb}) => {
  'id': id,
  'code': 'SP00000$id',
  'barcode': null,
  'name': 'Banh gau',
  'categoryId': 1,
  'categoryName': 'Muc 1',
  'unitId': 1,
  'unitName': 'goi',
  'salePrice': 5000,
  'stockQty': 0,
  'trackStock': true,
  'version': 1,
  'thumbUrl': thumb,
  'imageUrl': thumb,
};

Dio client(FakeAdapter a) => createApiClient(
  tokens: MemoryTokens('tok', 'r'),
  onRefreshed: (_) {},
  onSessionExpired: () {},
  baseUrl: 'http://x',
)..httpClientAdapter = a;

Future<FakeAdapter> pumpApp(
  WidgetTester t,
  ResponseBody Function(RequestOptions) extra, {
  bool canManage = true,
  PhotoSource? photo,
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
      case '/api/categories':
      case '/api/units':
        return json(200, {
          'items': [
            {'id': 1, 'name': 'Muc 1'},
          ],
        });
    }
    return extra(o);
  });
  await t.pumpWidget(
    ProviderScope(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
        apiProvider.overrideWithValue(
          Dio(BaseOptions(baseUrl: 'http://x'))..httpClientAdapter = adapter,
        ),
        if (photo != null) photoSourceProvider.overrideWithValue(photo),
      ],
      child: const GroceryApp(),
    ),
  );
  await t.pumpAndSettle();
  return adapter;
}

Future<void> openForm(WidgetTester t) async {
  await t.tap(find.byKey(const Key('nav_products')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('fab_add')));
  await t.pumpAndSettle();
}

Future<void> fillForm(WidgetTester t) async {
  await t.enterText(find.byKey(const Key('f_name')), 'Banh gau');
  await t.tap(find.byKey(const Key('pick_category')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('category_1')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('pick_unit')));
  await t.pumpAndSettle();
  await t.tap(find.byKey(const Key('unit_1')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('f_price')), '5000');
}

ResponseBody emptyList() => json(200, {
  'items': [],
  'page': 1,
  'pageSize': 20,
  'totalItems': 0,
  'totalPages': 1,
});

int count(FakeAdapter a, String method, String path) =>
    a.calls.where((c) => c.method == method && c.path == path).length;

void main() {
  setUp(ImageCache2.clear);

  test('T-427: nén ảnh 4000x3000 -> cạnh dài 1024, JPEG', () {
    final src = Uint8List.fromList(
      img.encodeJpg(img.Image(width: 4000, height: 3000), quality: 90),
    );
    final out = compressImageSync(src);
    final d = img.decodeJpg(out)!;
    expect(d.width, 1024);
    expect(d.height, 768);
    final small = img.decodeJpg(
      compressImageSync(
        Uint8List.fromList(img.encodePng(img.Image(width: 300, height: 500))),
      ),
    )!;
    expect((small.width, small.height), (300, 500));
  });

  testWidgets('T-427: PUT ảnh lỗi -> SP đã lưu, Thử lại chỉ gửi PUT', (
    t,
  ) async {
    var putOk = false;
    final a = await pumpApp(t, (o) {
      if (o.path == '/api/products' && o.method == 'GET') return emptyList();
      if (o.path == '/api/products' && o.method == 'POST') {
        return json(201, {'product': prod(1), 'warnings': []});
      }
      if (o.path == '/api/products/1/image') {
        return putOk
            ? json(200, {'imageUrl': '/i', 'thumbUrl': '/t'})
            : json(500, {'code': 'X', 'detail': 'loi'});
      }
      return json(404, {'code': 'NOT_FOUND'});
    }, photo: FakePhoto(bytes: png));
    await openForm(t);
    await fillForm(t);
    await t.ensureVisible(find.byKey(const Key('img_gallery')));
    await t.tap(find.byKey(const Key('img_gallery')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('img_preview')), findsOneWidget);
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('saved_code')), findsOneWidget);
    expect(find.text('Chưa tải được ảnh'), findsOneWidget);
    expect(count(a, 'PUT', '/api/products/1/image'), 1);
    putOk = true;
    await t.tap(find.text('Thử lại'));
    await t.pumpAndSettle();
    expect(count(a, 'PUT', '/api/products/1/image'), 2);
    expect(count(a, 'POST', '/api/products'), 1);
  });

  testWidgets('T-427: từ chối quyền camera -> khối hướng dẫn, vẫn lưu được', (
    t,
  ) async {
    final a = await pumpApp(t, (o) {
      if (o.path == '/api/products' && o.method == 'GET') return emptyList();
      return json(201, {'product': prod(1), 'warnings': []});
    }, photo: FakePhoto(denied: true));
    await openForm(t);
    await fillForm(t);
    await t.ensureVisible(find.byKey(const Key('img_camera')));
    await t.tap(find.byKey(const Key('img_camera')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('img_perm_help')), findsOneWidget);
    expect(find.byKey(const Key('img_open_settings')), findsOneWidget);
    await t.ensureVisible(find.byKey(const Key('f_save')));
    await t.tap(find.byKey(const Key('f_save')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('saved_code')), findsOneWidget);
    expect(count(a, 'PUT', '/api/products/1/image'), 0);
  });

  group('T-428 ProductImage', () {
    Future<FakeAdapter> pumpImg(WidgetTester t, String? url, int status) async {
      final a = FakeAdapter(
        (o) => status == 200
            ? ResponseBody.fromBytes(png, 200)
            : json(status, {'code': 'NOT_FOUND'}),
      );
      await t.pumpWidget(
        ProviderScope(
          overrides: [apiProvider.overrideWithValue(client(a))],
          child: MaterialApp(home: ProductImage(url: url)),
        ),
      );
      await t.pumpAndSettle();
      return a;
    }

    testWidgets('có thumbUrl: gọi đúng URL kèm Authorization', (t) async {
      final a = await pumpImg(t, '/api/products/5/image?size=thumb&v=abc', 200);
      expect(a.calls.single.uri.path, '/api/products/5/image');
      expect(a.calls.single.uri.query, 'size=thumb&v=abc');
      expect(a.calls.single.headers['Authorization'], 'Bearer tok');
      expect(find.byKey(const Key('product_image')), findsOneWidget);
    });

    testWidgets('thumbUrl null -> hình mẫu, không gọi API', (t) async {
      final a = await pumpImg(t, null, 200);
      expect(a.calls, isEmpty);
      expect(
        find.byKey(const Key('product_image_placeholder')),
        findsOneWidget,
      );
    });

    testWidgets('404 -> Không có ảnh, không crash', (t) async {
      await pumpImg(t, '/api/products/6/image?size=thumb&v=x', 404);
      expect(
        find.byKey(const Key('product_image_unavailable')),
        findsOneWidget,
      );
      expect(t.takeException(), isNull);
    });

    testWidgets('URL đã đệm thì không tải lại', (t) async {
      await pumpImg(t, '/api/products/7/image?v=1', 200);
      final a = await pumpImg(t, '/api/products/7/image?v=1', 200);
      expect(a.calls, isEmpty);
      expect(find.byKey(const Key('product_image')), findsOneWidget);
    });
  });

  test('FIX-020 BUG-027: /api/me của phiên cũ không giữ quyền', () async {
    final adapter = FakeAdapter((o) {
      if (o.path == '/api/me') {
        return json(200, {
          'user': authBody('a', 'r', role: 'Staff', canManage: true)['user'],
          'lastStoreId': 1,
          'stores': [],
        });
      }
      return json(404, {'code': 'NOT_FOUND'});
    });
    final c = ProviderContainer(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens(null, null)),
        apiProvider.overrideWithValue(
          Dio(BaseOptions(baseUrl: 'http://x'))..httpClientAdapter = adapter,
        ),
      ],
    );
    addTearDown(c.dispose);
    c.listen(meProvider, (_, _) {});
    c.listen(canManageProductsProvider, (_, _) {});
    final auth = c.read(authProvider.notifier);
    await auth.setSession(
      AuthSession.fromJson(authBody('a', 'r', canManage: true)),
    );
    await c.read(meProvider.future);
    expect(c.read(canManageProductsProvider), isTrue);

    final nv1 = authBody('b', 'r2', canManage: false);
    (nv1['user'] as Map)['id'] = 2;
    await auth.setSession(AuthSession.fromJson(nv1));
    expect(c.read(canManageProductsProvider), isFalse);
    await Future<void>.delayed(const Duration(milliseconds: 50));
    expect(c.read(canManageProductsProvider), isFalse);
  });

  testWidgets('FIX-020 BUG-025: Nhập mã 360x640 có bàn phím không tràn', (
    t,
  ) async {
    t.view.physicalSize = const Size(360, 640);
    t.view.devicePixelRatio = 1;
    t.view.viewInsets = const FakeViewPadding(bottom: 260);
    addTearDown(t.view.reset);
    addTearDown(t.view.resetViewInsets);
    await pumpApp(t, (o) => json(404, {'code': 'NOT_FOUND'}));
    await t.tap(find.byKey(const Key('nav_sell')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('manual_find')), findsOneWidget);
    expect(t.takeException(), isNull);
  });
}
