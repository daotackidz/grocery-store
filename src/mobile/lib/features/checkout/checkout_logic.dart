import 'dart:math';

/// Tiền thừa = khách đưa - tổng; âm nghĩa là chưa đủ tiền.
num changeFor(num total, num received) => received - total;

bool cashEnough(num total, num? received) =>
    received != null && received >= total;

/// Gợi ý tiền chẵn: "Đủ tiền" và các mệnh giá lớn hơn hoặc bằng tổng.
List<num> cashSuggestions(num total) {
  const denoms = [20000, 50000, 100000, 200000, 500000];
  return [
    total,
    for (final d in denoms)
      if (d >= total && d != total) d,
  ];
}

String newRequestId([Random? rng]) {
  final r = rng ?? Random.secure();
  final b = List<int>.generate(16, (_) => r.nextInt(256));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  final h = b.map((x) => x.toRadixString(16).padLeft(2, '0')).join();
  return '${h.substring(0, 8)}-${h.substring(8, 12)}-${h.substring(12, 16)}-'
      '${h.substring(16, 20)}-${h.substring(20)}';
}

/// Giữ `clientRequestId` cho tới khi nội dung đơn đổi (giá mới, bỏ món) hoặc tạo thành công.
class RequestIdHolder {
  RequestIdHolder([String Function()? gen]) : _gen = gen ?? newRequestId;
  final String Function() _gen;
  String? _id;

  String get current => _id ??= _gen();
  void reset() => _id = null;
}
