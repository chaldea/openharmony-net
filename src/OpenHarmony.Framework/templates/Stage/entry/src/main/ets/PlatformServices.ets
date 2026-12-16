import platform from 'libopenharmony_framework.so';
import { common, bundleManager, abilityAccessCtrl, Permissions } from '@kit.AbilityKit';
import { inputMethod } from '@kit.IMEKit';
import { picker, fileIo as fs, fileUri } from '@kit.CoreFileKit';
import { photoAccessHelper } from '@kit.MediaLibraryKit';
import { camera, cameraPicker } from '@kit.CameraKit';
import { pasteboard, deviceInfo, batteryInfo } from '@kit.BasicServicesKit';
import { i18n } from '@kit.LocalizationKit';
import { sensor, vibrator } from '@kit.SensorServiceKit';
import { window, UIContext } from '@kit.ArkUI';
import { connection } from '@kit.NetworkKit';
import { accessibility } from '@kit.AccessibilityKit';
import { notificationManager } from '@kit.NotificationKit';
import { geoLocationManager } from '@kit.LocationKit';
import { BusinessError } from '@kit.BasicServicesKit';

function acceleration(event: sensor.AccelerometerResponse): void {
  platform.complete(JSON.stringify(['motion', 'accel', String(event.x), String(event.y), String(event.z)]));
}

function orientation(event: sensor.OrientationResponse): void {
  platform.complete(JSON.stringify(['motion', 'orientation', String(event.alpha), String(event.beta), String(event.gamma)]));
}

export function stopMotion(): void {
  try { sensor.off(sensor.SensorId.ACCELEROMETER, acceleration); } catch {}
  try { sensor.off(sensor.SensorId.ORIENTATION, orientation); } catch {}
}

async function importFile(context: common.UIAbilityContext, uri: string, id: string): Promise<string> {
  const name = new fileUri.FileUri(uri).name;
  if (!name || name === '.' || name === '..' || name.includes('/')) throw new Error('Invalid file name');
  const dir = context.cacheDir + '/picker-' + id;
  await fs.mkdir(dir);
  const file = await fs.open(uri, fs.OpenMode.READ_ONLY);
  try {
    await fs.copyFile(file.fd, dir + '/' + name);
    return dir + '/' + name;
  } finally {
    await fs.close(file);
  }
}

class PermissionDenied extends Error {
  code: number = 201;
  constructor(reason: string) { super(reason); }
}

async function invoke(ui: UIContext, args: string[]): Promise<string[]> {
  const context = ui.getHostContext() as common.UIAbilityContext;
  const a = args[2];
  const b = args[3];
  switch (args[1]) {
    case 'select': {
      const options = new picker.DocumentSelectOptions();
      options.maxSelectNumber = a === 'many' ? 100 : 1;
      if (args.length > 3) options.fileSuffixFilters = args.slice(3);
      const uris = await new picker.DocumentViewPicker(context).select(options);
      const paths: string[] = [];
      for (let i = 0; i < uris.length; i++) {
        paths.push(await importFile(context, uris[i], args[0] + '-' + i));
      }
      return paths;
    }
    case 'capture': {
      const type = a === 'video' ? cameraPicker.PickerMediaType.VIDEO : cameraPicker.PickerMediaType.PHOTO;
      const result = await cameraPicker.pick(context, [type], {
        cameraPosition: b === 'front' ? camera.CameraPosition.CAMERA_POSITION_FRONT : camera.CameraPosition.CAMERA_POSITION_BACK
      });
      return result.resultCode === 0 ? [await importFile(context, result.resultUri, args[0])] : [];
    }
    case 'gallery': {
      const options = new photoAccessHelper.PhotoSelectOptions();
      options.MIMEType = a === 'photo' ? photoAccessHelper.PhotoViewMIMETypes.IMAGE_TYPE :
        a === 'video' ? photoAccessHelper.PhotoViewMIMETypes.VIDEO_TYPE : photoAccessHelper.PhotoViewMIMETypes.IMAGE_VIDEO_TYPE;
      options.maxSelectNumber = Number(b);
      const result = await new photoAccessHelper.PhotoViewPicker().select(options);
      const files: string[] = [];
      for (let i = 0; i < result.photoUris.length; i++) {
        files.push(await importFile(context, result.photoUris[i], args[0] + '-' + i));
      }
      return files;
    }
    case 'motion':
      if (a === 'accel') {
        if (b === 'on') sensor.on(sensor.SensorId.ACCELEROMETER, acceleration, { interval: 100000000 });
        else sensor.off(sensor.SensorId.ACCELEROMETER, acceleration);
      } else {
        if (b === 'on') sensor.on(sensor.SensorId.ORIENTATION, orientation, { interval: 100000000 });
        else sensor.off(sensor.SensorId.ORIENTATION, orientation);
      }
      break;
    case 'device':
      return [deviceInfo.productModel, deviceInfo.brand, deviceInfo.osFullName, String(deviceInfo.productModel.includes('emulator'))];
    case 'bundle': {
      const info = await bundleManager.getBundleInfoForSelf(bundleManager.BundleFlag.GET_BUNDLE_INFO_DEFAULT);
      return [info.name, info.versionName, String(info.versionCode)];
    }
    case 'battery':
      return [String(batteryInfo.batterySOC), String(batteryInfo.chargingStatus === batteryInfo.BatteryChargeState.ENABLE)];
    case 'directories': return [context.filesDir, context.cacheDir, context.tempDir];
    case 'language': return [i18n.System.getSystemLanguage()];
    case 'copy':
      await pasteboard.getSystemPasteboard().setData(pasteboard.createData(pasteboard.MIMETYPE_TEXT_PLAIN, a));
      break;
    case 'paste': {
      const manager = abilityAccessCtrl.createAtManager();
      const permission: Permissions = 'ohos.permission.READ_PASTEBOARD';
      if (manager.checkAccessTokenSync(context.applicationInfo.accessTokenId, permission) !== 0) {
        throw new PermissionDenied('Pasteboard read permission not provisioned');
      }
      return [(await pasteboard.getSystemPasteboard().getData()).getPrimaryText()];
    }
    case 'open':
      await context.startAbility({ action: 'ohos.want.action.viewData', entities: ['entity.system.browsable'], uri: a });
      break;
    case 'toast': ui.getPromptAction().showToast({ message: a, duration: Number(b) }); break;
    case 'vibrate':
      await vibrator.startVibration({ type: 'time', duration: Number(a) }, { usage: 'touch' });
      break;
    case 'keyboard': {
      const controller = inputMethod.getController();
      if (a === 'show') await controller.showTextInput();
      else await controller.hideTextInput();
      break;
    }
    case 'status': await (await window.getLastWindow(context)).setSpecificSystemBarEnabled('status', a === 'show'); break;
    case 'foreground': await (await window.getLastWindow(context)).setWindowSystemBarProperties({ statusBarContentColor: a }); break;
    case 'background': await (await window.getLastWindow(context)).setWindowSystemBarProperties({ statusBarColor: a }); break;
    case 'reader': return [String(accessibility.isScreenReaderOpenSync())];
    case 'announce': {
      const event = new accessibility.EventInfo('announceForAccessibility', context.applicationInfo.name, 'common');
      event.textAnnouncedForAccessibility = a;
      await accessibility.sendAccessibilityEvent(event);
      break;
    }
    case 'network': {
      if (!(await connection.hasDefaultNet())) return ['None'];
      const caps = await connection.getNetCapabilities(await connection.getDefaultNet());
      if (caps.bearerTypes.includes(connection.NetBearType.BEARER_WIFI)) return ['Wifi'];
      if (caps.bearerTypes.includes(connection.NetBearType.BEARER_CELLULAR)) return ['Cellular'];
      return ['Other'];
    }
    case 'locationAccess': {
      const manager = abilityAccessCtrl.createAtManager();
      const permissions: Permissions[] = ['ohos.permission.APPROXIMATELY_LOCATION', 'ohos.permission.LOCATION'];
      if (a === 'request') await manager.requestPermissionsFromUser(context, permissions);
      const token = context.applicationInfo.accessTokenId;
      return [String(manager.checkAccessTokenSync(token, permissions[1]) === 0),
        String(manager.checkAccessTokenSync(token, permissions[0]) === 0)];
    }
    case 'location': {
      const manager = abilityAccessCtrl.createAtManager();
      if (manager.checkAccessTokenSync(context.applicationInfo.accessTokenId, 'ohos.permission.APPROXIMATELY_LOCATION') !== 0) {
        throw new PermissionDenied('Location permission denied');
      }
      const fix = await geoLocationManager.getCurrentLocation({
        priority: a === 'precise' ? geoLocationManager.LocationRequestPriority.ACCURACY :
          geoLocationManager.LocationRequestPriority.FIRST_FIX, timeoutMs: Number(b)
      });
      return [String(fix.timeStamp), String(fix.latitude), String(fix.longitude), String(fix.accuracy)];
    }
    case 'notifications':
      if (a === 'request') await notificationManager.requestEnableNotification(context);
      return [String(await notificationManager.isNotificationEnabled())];
    case 'notify':
      await notificationManager.publish({ id: Number(a), content: {
        notificationContentType: notificationManager.ContentType.NOTIFICATION_CONTENT_BASIC_TEXT,
        normal: { title: b, text: args[4] }
      } });
      break;
    case 'cancel':
      if (a) await notificationManager.cancel(Number(a));
      else await notificationManager.cancelAll();
      break;
    default: throw new Error('Unknown platform operation');
  }
  return [];
}

export async function dispatch(ui: UIContext, json: string): Promise<void> {
  const args = JSON.parse(json) as string[];
  try {
    const result = await invoke(ui, args);
    const cancelled = ['select', 'gallery', 'capture'].includes(args[1]) && !result.length;
    platform.complete(JSON.stringify([args[0], cancelled ? 'cancel' : 'ok', ...result]));
  } catch (error) {
    const e = error as BusinessError;
    const status = e.code === 201 ? 'denied' : e.code === 801 ? 'unsupported' :
      e.code === 13900042 ? 'cancel' : 'error';
    platform.complete(JSON.stringify([args[0], status, args[1] + ': ' + e.code + ' ' + e.message]));
  }
}
