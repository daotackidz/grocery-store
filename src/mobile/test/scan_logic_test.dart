import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/api_client.dart';
import 'package:grocery_mobile/features/scan/scan_logic.dart';

void main() {
  feedbackTests();
  pasteAndImageTests();
  test('chuẩn hóa mã: bỏ khoảng trắng, nhập tay tự viết hoa', () {
    expect(normalizeCode('  th01: sp000001 \n'), 'th01:sp000001');
    expect(normalizeCode(' th01 : sp000001', upper: true), 'TH01:SP000001');
    expect(normalizeCode('   '), '');
  });

  test('chống quét lặp 1,5 giây cùng một mã', () {
    final d = ScanDebouncer();
    final t = DateTime(2026, 1, 1, 8);
    expect(d.accept('A', t), isTrue);
    expect(d.accept('A', t.add(const Duration(milliseconds: 1000))), isFalse);
    expect(d.accept('B', t.add(const Duration(milliseconds: 1100))), isTrue);
    expect(d.accept('B', t.add(const Duration(milliseconds: 2599))), isFalse);
    expect(d.accept('B', t.add(const Duration(milliseconds: 2600))), isTrue);
  });

  test('ánh xạ lỗi lookup sang thông báo tiếng Việt', () {
    var r = lookupErrorResult(
      ApiException(
        'x',
        code: 'LABEL_OTHER_STORE',
        errors: {'storeCode': 'TH02'},
      ),
    );
    expect(r.kind, LookupKind.otherStore);
    expect(r.message, 'Tem này thuộc cửa hàng khác (TH02)');
    r = lookupErrorResult(ApiException('x', code: 'NOT_FOUND'));
    expect(r.message, 'Không tìm thấy sản phẩm');
    r = lookupErrorResult(ApiException('x', code: 'NETWORK'));
    expect(r.message, 'Không kết nối được máy chủ');
    expect(lookupErrorResult(ApiException('Lỗi lạ')).message, 'Lỗi lạ');
  });

  test('barcode hợp lệ: 6-14 ký tự chữ-số, không có dấu hai chấm', () {
    expect(isValidBarcode('8930000000017'), isTrue);
    expect(isValidBarcode('ABC123'), isTrue);
    expect(isValidBarcode('12345'), isFalse);
    expect(isValidBarcode('123456789012345'), isFalse);
    expect(isValidBarcode('TH01:SP000001'), isFalse);
    expect(isValidBarcode('12 3456'), isFalse);
  });
}

class _FakeDevice implements FeedbackDevice {
  final log = <String>[];
  @override
  Future<void> vibrate(int pulses) async => log.add('vibrate$pulses');
  @override
  Future<void> tone(FeedbackKind kind) async => log.add('tone_${kind.name}');
}

void feedbackTests() {
  group('phản hồi quét (T-416)', () {
    test('chọn kiểu theo kết quả tra', () {
      expect(
        feedbackKindFor(const LookupResult(LookupKind.found)),
        FeedbackKind.success,
      );
      for (final k in [
        LookupKind.notFound,
        LookupKind.otherStore,
        LookupKind.error,
        LookupKind.network,
      ]) {
        expect(feedbackKindFor(LookupResult(k)), FeedbackKind.failure);
      }
    });

    test(
      'thành công rung 1 nhịp, thất bại rung 2 nhịp, âm khác nhau',
      () async {
        final d = _FakeDevice();
        await playScanFeedback(
          d,
          FeedbackKind.success,
          haptic: true,
          sound: true,
        );
        await playScanFeedback(
          d,
          FeedbackKind.failure,
          haptic: true,
          sound: true,
        );
        expect(d.log, ['vibrate1', 'tone_success', 'vibrate2', 'tone_failure']);
      },
    );

    test('tắt công tắc thì không phát', () async {
      final d = _FakeDevice();
      await playScanFeedback(
        d,
        FeedbackKind.success,
        haptic: false,
        sound: false,
      );
      expect(d.log, isEmpty);
      await playScanFeedback(
        d,
        FeedbackKind.failure,
        haptic: false,
        sound: true,
      );
      expect(d.log, ['tone_failure']);
    });

    test('thẻ mở thì bỏ qua mã mới; đóng thẻ đọc tiếp cùng mã', () {
      final g = ScanGate();
      final t = DateTime(2026);
      expect(g.accept('A', t), isTrue);
      g.open = true;
      expect(g.accept('B', t.add(const Duration(seconds: 5))), isFalse);
      g.release(t.add(const Duration(seconds: 6)));
      expect(g.accept('A', t.add(const Duration(seconds: 6))), isTrue);
    });
  });
}

void pasteAndImageTests() {
  group('normalizePasted (UC20-10, 11, 12)', () {
    test('rỗng', () {
      expect(normalizePasted('  \n ').error, 'Bộ nhớ tạm trống');
      expect(normalizePasted(null).error, 'Bộ nhớ tạm trống');
    });
    test('101 ký tự', () {
      expect(normalizePasted('a' * 101).error, 'Nội dung dán không phải mã');
      expect(normalizePasted('a' * 100).code, 'a' * 100);
    });
    test('nhiều dòng lấy dòng không rỗng đầu', () {
      expect(normalizePasted('\n\nSP000001\nSP000002').code, 'SP000001');
    });
    test('trim', () => expect(normalizePasted('  sp000001 ').code, 'sp000001'));
  });
  group('validateImageFile', () {
    test('11 MB', () {
      expect(
        validateImageFile('a.jpg', 11 * 1024 * 1024),
        'Ảnh quá lớn (tối đa 10 MB)',
      );
    });
    test('PDF', () {
      expect(
        validateImageFile('a.pdf', 100),
        'Chỉ hỗ trợ ảnh JPEG, PNG, WebP, HEIC',
      );
    });
    test(
      'HEIC hợp lệ',
      () => expect(validateImageFile('A.HEIC', 1000), isNull),
    );
  });
}
