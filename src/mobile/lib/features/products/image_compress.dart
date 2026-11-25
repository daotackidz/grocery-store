import 'package:flutter/foundation.dart';
import 'package:image/image.dart' as img;

const maxImageSide = 1024;

/// Nén ảnh: cạnh dài <= 1024, JPEG chất lượng 80. Ném FormatException nếu không đọc được ảnh.
Uint8List compressImageSync(Uint8List bytes) {
  final decoded = img.decodeImage(bytes);
  if (decoded == null) throw const FormatException('Không đọc được ảnh');
  var im = img.bakeOrientation(decoded);
  final longest = im.width > im.height ? im.width : im.height;
  if (longest > maxImageSide) {
    im = im.width >= im.height
        ? img.copyResize(im, width: maxImageSide)
        : img.copyResize(im, height: maxImageSide);
  }
  return Uint8List.fromList(img.encodeJpg(im, quality: 80));
}

Future<Uint8List> compressImage(Uint8List bytes) =>
    compute(compressImageSync, bytes);
