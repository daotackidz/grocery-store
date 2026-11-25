import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import 'package:permission_handler/permission_handler.dart';

import 'image_compress.dart';

class PhotoPermissionDenied implements Exception {}

/// Chụp/chọn ảnh rồi nén; tách ra để test thay thế được.
abstract class PhotoSource {
  /// null nếu người dùng hủy. Ném [PhotoPermissionDenied] khi bị từ chối quyền,
  /// [FormatException] khi không đọc được ảnh.
  Future<Uint8List?> pick({required bool camera});
  Future<void> openSettings();
}

class DevicePhotoSource implements PhotoSource {
  @override
  Future<Uint8List?> pick({required bool camera}) async {
    final XFile? f;
    try {
      f = await ImagePicker().pickImage(
        source: camera ? ImageSource.camera : ImageSource.gallery,
        maxWidth: maxImageSide.toDouble(),
        maxHeight: maxImageSide.toDouble(),
        imageQuality: 80, // iOS: đổi HEIC sang JPEG tại đây
      );
    } on PlatformException catch (e) {
      if (e.code.contains('access_denied')) throw PhotoPermissionDenied();
      rethrow;
    }
    if (f == null) return null;
    return compressImage(await f.readAsBytes());
  }

  @override
  Future<void> openSettings() => openAppSettings();
}

final photoSourceProvider = Provider<PhotoSource>((ref) => DevicePhotoSource());
