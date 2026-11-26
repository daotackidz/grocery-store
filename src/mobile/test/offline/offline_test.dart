import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/api_client.dart';
import 'package:grocery_mobile/core/theme.dart';
import 'package:grocery_mobile/features/offline/catalog_store.dart';
import 'package:grocery_mobile/features/offline/catalog_sync.dart';
import 'package:grocery_mobile/features/offline/offline_lookup.dart';
import 'package:grocery_mobile/features/scan/result_sheet.dart';
import 'package:grocery_mobile/features/scan/scan_logic.dart';

CatalogItem item(
  int id,
  String code,
  String name, {
  String? barcode,
  String? scaleCode,
  num price = 5000,
}) => CatalogItem(
  id: id,
  code: code,
  name: name,
  unitId: 1,
  unitName: 'cai',
  salePrice: price,
  barcode: barcode,
  scaleCode: scaleCode,
);

const scaleOn = ScaleConfig(enabled: true, prefix: '20', priceUnit: 1);

SyncPage page(
  List<CatalogItem> up, {
  List<int> removed = const [],
  String? cursor,
  String since = '2026-01-01T00:00:00Z',
}) => SyncPage(
  upserts: up,
  removedIds: removed,
  nextCursor: cursor,
  nextSince: since,
  scale: scaleOn,
);

final now = DateTime.utc(2026, 1, 1, 12);

Future<CatalogStore> seeded() async {
  final s = CatalogStore(MemoryCatalogStorage());
  final d = await fetchCatalog(
    storeId: 1,
    now: now,
    fetch: ({since, cursor, limit = 1000}) async => page([
      item(1, 'SP000001', 'Nước suối Lavie', barcode: '8934563138164'),
      item(2, 'SP000002', 'Kẹo', barcode: '012345678905'),
      item(3, 'SP000003', 'Thịt heo', scaleCode: '00123'),
    ]),
  );
  await s.replace(d);
  return s;
}

void main() {
  test(
    'sync đầy đủ rồi gia tăng (2 upsert + 1 removed) -> đúng số dòng',
    () async {
      final s = await seeded();
      expect(s.count, 3);
      final calls = <String?>[];
      final d = await fetchCatalog(
        storeId: 1,
        now: now.add(const Duration(hours: 1)),
        current: s.data,
        fetch: ({since, cursor, limit = 1000}) async {
          calls.add(since);
          return page(
            [
              item(4, 'SP000004', 'Mới'),
              item(1, 'SP000001', 'Nước suối', price: 6000),
            ],
            removed: [2],
          );
        },
      );
      await s.replace(d);
      expect(calls.single, '2026-01-01T00:00:00Z');
      expect(s.count, 3);
      expect(s.byCode('sp000001')!.salePrice, 6000);
      expect(s.byBarcode('012345678905'), isNull);
    },
  );

  test('quá 7 ngày hoặc khác cửa hàng thì tải lại toàn bộ', () async {
    final s = await seeded();
    String? seen = 'x';
    await fetchCatalog(
      storeId: 1,
      now: now.add(const Duration(days: 8)),
      current: s.data,
      fetch: ({since, cursor, limit = 1000}) async {
        seen = since;
        return page([]);
      },
    );
    expect(seen, isNull);
  });

  test('lỗi ở trang 2 -> dữ liệu cũ nguyên vẹn (UC30-9)', () async {
    final s = await seeded();
    var n = 0;
    await expectLater(
      fetchCatalog(
        storeId: 1,
        now: now.add(const Duration(hours: 1)),
        current: s.data,
        fetch: ({since, cursor, limit = 1000}) async {
          if (++n == 2) throw ApiException('x', code: 'NETWORK');
          return page([item(9, 'SP000009', 'Z')], cursor: 'c1');
        },
      ),
      throwsA(isA<ApiException>()),
    );
    expect(s.count, 3);
    expect(s.byCode('SP000009'), isNull);
  });

  test('đăng xuất/đổi cửa hàng -> kho rỗng (UC30-10)', () async {
    final s = await seeded();
    await s.clear();
    expect(s.count, 0);
    expect(s.data, isNull);
    final reload = CatalogStore(s.storage);
    await reload.load();
    expect(reload.count, 0);
  });

  test('kho sống qua lần mở app (đọc lại từ storage)', () async {
    final s = await seeded();
    final again = CatalogStore(s.storage);
    await again.load();
    expect(again.count, 3);
  });

  test('tra 20.000 SP theo barcode < 1 giây', () async {
    final s = CatalogStore(MemoryCatalogStorage());
    final items = {
      for (var i = 1; i <= 20000; i++)
        i: item(
          i,
          'SP${i.toString().padLeft(6, '0')}',
          'SP $i',
          barcode: '893${i.toString().padLeft(10, '0')}',
        ),
    };
    await s.replace(
      CatalogData(
        storeId: 1,
        items: items,
        scale: scaleOn,
        nextSince: 's',
        syncedAt: now,
      ),
    );
    final sw = Stopwatch()..start();
    final r = offlineLookup(s, '8930000019999', storeCode: 'TH01');
    sw.stop();
    expect(r.kind, LookupKind.found);
    expect(sw.elapsedMilliseconds, lessThan(1000));
  });

  group('tra offline (cùng bộ ca với API)', () {
    late CatalogStore s;
    setUp(() async => s = await seeded());
    LookupResult q(String v) => offlineLookup(s, v, storeCode: 'TH01');

    test('barcode, tem cửa hàng, code gõ tay', () {
      expect(q('8934563138164').product!.name, 'Nước suối Lavie');
      expect(q('8934563138164').offline, isTrue);
      expect(q('TH01:SP000001').product!.code, 'SP000001');
      expect(q('sp000001').product!.code, 'SP000001');
      expect(q('  sp000001 ').kind, LookupKind.found);
    });

    test('tem cửa hàng khác', () {
      final r = q('TH02:SP000001');
      expect(r.kind, LookupKind.otherStore);
      expect(r.message, 'Tem này thuộc cửa hàng khác (TH02)');
    });

    test('12 <-> 13 số', () {
      expect(q('0012345678905').product!.code, 'SP000002');
      expect(q('012345678905').product!.code, 'SP000002');
      expect(q('12345678905').kind, LookupKind.notFound);
    });

    test('tem cân 2000123450001 -> 45.000', () {
      final r = q('2000123450001');
      expect(r.kind, LookupKind.found);
      expect(r.product!.name, 'Thịt heo');
      expect(r.product!.scaleAmount, 45000);
      expect(q('2000123450002').message, 'Mã cân không hợp lệ');
    });

    test('không thấy -> thông báo kèm giờ cập nhật', () {
      final r = q('9999999999994');
      expect(r.kind, LookupKind.notFound);
      expect(
        r.message,
        startsWith('Không tìm thấy trong dữ liệu offline (cập nhật lúc'),
      );
    });

    test('tìm tên không dấu "nuoc suoi"', () {
      expect(s.searchName('nuoc suoi').single.code, 'SP000001');
    });
  });

  test(
    'phân loại lỗi: timeout/500/connection -> offline; 403/404 -> không',
    () {
      expect(isOfflineFailure(ApiException('x', code: 'NETWORK')), isTrue);
      expect(isOfflineFailure(ApiException('x', status: 500)), isTrue);
      expect(
        isOfflineFailure(ApiException('x', status: 403, code: 'FORBIDDEN')),
        isFalse,
      );
      expect(
        isOfflineFailure(ApiException('x', status: 404, code: 'NOT_FOUND')),
        isFalse,
      );
      expect(
        lookupErrorResult(ApiException('x', status: 500)).kind,
        LookupKind.network,
      );
      expect(
        lookupErrorResult(
          ApiException('x', status: 404, code: 'NOT_FOUND'),
        ).kind,
        LookupKind.notFound,
      );
    },
  );

  test('tuổi dữ liệu: 25 giờ cảnh báo, 8 ngày chặn (UC30-6, 7)', () {
    expect(
      offlineAge(now, now.add(const Duration(hours: 2))),
      OfflineAge.fresh,
    );
    expect(
      offlineAge(now, now.add(const Duration(hours: 25))),
      OfflineAge.stale,
    );
    expect(
      offlineAge(now, now.add(const Duration(days: 8))),
      OfflineAge.blocked,
    );
  });

  testWidgets(
    'offline: Thêm vào giỏ vô hiệu "Cần kết nối mạng", ẩn tồn (UC30-5)',
    (t) async {
      final s = await seeded();
      final r = offlineLookup(s, '8934563138164', storeCode: 'TH01');
      var added = false;
      await t.pumpWidget(
        ProviderScope(
          child: MaterialApp(
            theme: buildAppTheme(),
            home: Scaffold(
              body: ResultSheet(
                result: r,
                priceOnly: false,
                canCreate: true,
                onAdd: (_) => added = true,
              ),
            ),
          ),
        ),
      );
      final btn = t.widget<FilledButton>(find.byKey(const Key('add_to_cart')));
      expect(btn.onPressed, isNull);
      expect(find.text('Cần kết nối mạng'), findsOneWidget);
      expect(find.byKey(const Key('offline_badge')), findsOneWidget);
      expect(find.byKey(const Key('product_stock')), findsNothing);
      expect(find.text('Không theo dõi tồn'), findsNothing);
      expect(added, isFalse);
    },
  );
}
