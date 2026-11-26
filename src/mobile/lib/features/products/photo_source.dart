import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:image_picker/image_picker.dart';
import 'package:path_provider/path_provider.dart';
import 'package:permission_handler/permission_handler.dart';

import 'image_compress.dart';

class PickedPhoto {
  const PickedPhoto(this.bytes, {this.path});
  final Uint8List bytes;

  /// Đường dẫn tệp `image_picker` để form xóa sau khi dùng xong.
  final String? path;
}

class PhotoPermissionDenied implements Exception {}

/// Chụp/chọn ảnh rồi nén; tách ra để test thay thế được.
abstract class PhotoSource {
  /// null nếu người dùng hủy. Ném [PhotoPermissionDenied] khi bị từ chối quyền,
  /// [FormatException] khi không đọc được ảnh.
  Future<PickedPhoto?> pick({required bool camera});
  Future<void> openSettings();
}

class DevicePhotoSource implements PhotoSource {
  @override
  Future<PickedPhoto?> pick({required bool camera}) async {
    final XFile? f;
    final before = await _cacheEntries();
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
    if (f == null) {
      await _deleteNew(before);
      return null;
    }
    try {
      final bytes = await compressImage(await f.readAsBytes());
      // Ảnh đã nằm trong bộ nhớ: dọn cả tệp gốc `cache/<uuid>/...` mà image_picker
      // để lại (XFile.path chỉ trỏ tới bản `scaled_*`).
      await _deleteNew(before);
      return PickedPhoto(bytes, path: f.path);
    } catch (_) {
      try {
        File(f.path).deleteSync();
      } catch (_) {}
      await _deleteNew(before);
      rethrow;
    }
  }

  Future<Set<String>> _cacheEntries() async {
    try {
      final d = await getTemporaryDirectory();
      return d.listSync().map((e) => e.path).toSet();
    } catch (_) {
      return {};
    }
  }

  // Chỉ xóa mục mới xuất hiện trong lần chọn này, không quét cache cũ.
  Future<void> _deleteNew(Set<String> before) async {
    try {
      final d = await getTemporaryDirectory();
      for (final e in d.listSync()) {
        if (before.contains(e.path)) continue;
        e.deleteSync(recursive: true);
      }
    } catch (_) {}
  }

  @override
  Future<void> openSettings() => openAppSettings();
}

final photoSourceProvider = Provider<PhotoSource>((ref) => DevicePhotoSource());
