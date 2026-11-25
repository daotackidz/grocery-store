import '../../core/api_client.dart';
import '../../core/models.dart';

/// Bỏ mọi khoảng trắng; nhập tay (A05) thì tự viết hoa.
String normalizeCode(String raw, {bool upper = false}) {
  final s = raw.replaceAll(RegExp(r'\s+'), '');
  return upper ? s.toUpperCase() : s;
}

/// Bỏ qua cùng một mã trong [window] kể từ lần được chấp nhận gần nhất.
class ScanDebouncer {
  ScanDebouncer({this.window = const Duration(milliseconds: 1500)});

  final Duration window;
  String? _code;
  DateTime? _at;

  bool accept(String code, DateTime now) {
    if (_code == code && _at != null && now.difference(_at!) < window) {
      return false;
    }
    _code = code;
    _at = now;
    return true;
  }
}

enum LookupKind { found, notFound, otherStore, scaleError, network, error }

class LookupResult {
  const LookupResult(
    this.kind, {
    this.product,
    this.message = '',
    this.offline = false,
  });

  final LookupKind kind;

  /// Kết quả tra từ kho cục bộ (BR-64).
  final bool offline;
  final Product? product;
  final String message;
}

LookupResult lookupErrorResult(ApiException e) {
  switch (e.code) {
    case 'LABEL_OTHER_STORE':
      final s = e.errors['storeCode'];
      return LookupResult(
        LookupKind.otherStore,
        message: 'Tem này thuộc cửa hàng khác${s == null ? '' : ' ($s)'}',
      );
    case 'SCALE_INVALID':
      return const LookupResult(
        LookupKind.scaleError,
        message: 'Mã cân không hợp lệ',
      );
    case 'SCALE_ZERO_PRICE':
      return const LookupResult(
        LookupKind.scaleError,
        message: 'Tem cân có giá 0',
      );
    case 'SCALE_PRODUCT_NOT_FOUND':
      return LookupResult(
        LookupKind.scaleError,
        message: e.message.isEmpty ? 'Không tìm thấy hàng cân' : e.message,
      );
    case 'NOT_FOUND':
      return const LookupResult(
        LookupKind.notFound,
        message: 'Không tìm thấy sản phẩm',
      );
    case 'NETWORK':
      return const LookupResult(
        LookupKind.network,
        message: 'Không kết nối được máy chủ',
      );
    default:
      if ((e.status ?? 0) >= 500) {
        return const LookupResult(
          LookupKind.network,
          message: 'Không kết nối được máy chủ',
        );
      }
      return LookupResult(LookupKind.error, message: e.message);
  }
}

/// Barcode bao bì: 6-14 ký tự chữ-số, không có `:`.
bool isValidBarcode(String s) => RegExp(r'^[A-Za-z0-9]{6,14}$').hasMatch(s);

enum FeedbackKind { success, failure }

/// Tìm thấy = thành công; mọi kết quả còn lại (404, tem cửa hàng khác, lỗi) = thất bại.
FeedbackKind feedbackKindFor(LookupResult r) =>
    r.kind == LookupKind.found ? FeedbackKind.success : FeedbackKind.failure;

/// Thiết bị phát phản hồi; tách ra để test thay bằng bản giả.
abstract class FeedbackDevice {
  Future<void> vibrate(int pulses);
  Future<void> tone(FeedbackKind kind);
}

/// Phát phản hồi 2 kiểu, tôn trọng công tắc rung/âm thanh ở A14.
Future<void> playScanFeedback(
  FeedbackDevice device,
  FeedbackKind kind, {
  required bool haptic,
  required bool sound,
}) async {
  if (haptic) {
    await device.vibrate(kind == FeedbackKind.success ? 1 : 2);
  }
  if (sound) await device.tone(kind);
}

/// Cổng nhận mã: bỏ qua khi thẻ kết quả đang mở và chống quét trùng 1,5 giây.
class ScanGate {
  ScanGate({ScanDebouncer? debouncer})
    : _debouncer = debouncer ?? ScanDebouncer();

  final ScanDebouncer _debouncer;
  bool open = false;

  bool accept(String code, DateTime now) =>
      !open && _debouncer.accept(code, now);

  /// Đóng thẻ: cho phép quét lại ngay cả mã vừa rồi.
  void release(DateTime now) {
    open = false;
    _debouncer.accept('', now);
  }
}

/// Kết quả chuẩn hóa nội dung dán: [code] hoặc [error].
class PasteResult {
  const PasteResult.code(String this.code) : error = null;
  const PasteResult.error(String this.error) : code = null;
  final String? code, error;
}

/// Lấy dòng không rỗng đầu tiên, trim; > 100 ký tự thì không phải mã.
PasteResult normalizePasted(String? text) {
  final line = (text ?? '')
      .split(RegExp(r'\r\n|\r|\n'))
      .map((l) => l.trim())
      .firstWhere((l) => l.isNotEmpty, orElse: () => '');
  if (line.isEmpty) return const PasteResult.error('Bộ nhớ tạm trống');
  if (line.length > 100) {
    return const PasteResult.error('Nội dung dán không phải mã');
  }
  return PasteResult.code(line);
}

const maxImageBytes = 10 * 1024 * 1024;

/// Trả thông báo lỗi nếu tệp ảnh không hợp lệ, null nếu hợp lệ.
String? validateImageFile(String name, int bytes) {
  final ext = name.contains('.') ? name.split('.').last.toLowerCase() : '';
  if (!const ['jpg', 'jpeg', 'png', 'webp', 'heic', 'heif'].contains(ext)) {
    return 'Chỉ hỗ trợ ảnh JPEG, PNG, WebP, HEIC';
  }
  if (bytes > maxImageBytes) return 'Ảnh quá lớn (tối đa 10 MB)';
  return null;
}
