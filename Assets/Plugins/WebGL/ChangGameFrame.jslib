var ChangGameFrameLib = {
  $ChangGameFrame: {
    frame: null,
    origin: null,
    listener: null,
    visibilityListener: null,

    close: function () {
      var lib = ChangGameFrame;
      if (lib.listener) {
        window.removeEventListener('message', lib.listener);
      }

      if (lib.visibilityListener) {
        document.removeEventListener('visibilitychange', lib.visibilityListener);
      }

      if (lib.frame && lib.frame.parentNode) {
        lib.frame.parentNode.removeChild(lib.frame);
      }

      lib.frame = null;
      lib.origin = null;
      lib.listener = null;
      lib.visibilityListener = null;
    },

    newString: function (value) {
      var size = lengthBytesUTF8(value) + 1;
      var buffer = _malloc(size);
      stringToUTF8(value, buffer, size);
      return buffer;
    },
  },

  ChangGameFrame_Open__deps: ['$ChangGameFrame'],
  ChangGameFrame_Open: function (urlPtr, originPtr, objectNamePtr, methodPtr) {
    var lib = ChangGameFrame;
    var url = UTF8ToString(urlPtr);
    var origin = UTF8ToString(originPtr);
    var objectName = UTF8ToString(objectNamePtr);
    var method = UTF8ToString(methodPtr);

    lib.close();

    var parsed;
    try {
      parsed = new URL(url);
    } catch (e) {
      return 0;
    }

    if (!origin || origin === 'null' || parsed.origin !== origin) {
      return 0;
    }

    var frame = document.createElement('iframe');
    frame.setAttribute('allow', 'autoplay; fullscreen');
    frame.setAttribute('referrerpolicy', 'no-referrer');
    frame.style.cssText = 'position:fixed;left:0;top:0;width:100%;height:100%;border:0;margin:0;padding:0;z-index:2147483000;background:#000;';

    lib.frame = frame;
    lib.origin = origin;
    lib.listener = function (event) {
      if (!lib.frame || event.origin !== lib.origin || event.source !== lib.frame.contentWindow) {
        return;
      }

      var data = typeof event.data === 'string' ? event.data : JSON.stringify(event.data);
      if (typeof data === 'string') {
        Module.SendMessage(objectName, method, data);
      }
    };

    lib.visibilityListener = function () {
      Module.SendMessage(objectName, 'OnVisibilityChanged', document.hidden ? '0' : '1');
    };

    window.addEventListener('message', lib.listener);
    document.addEventListener('visibilitychange', lib.visibilityListener);
    frame.src = url;
    document.body.appendChild(frame);
    return 1;
  },

  ChangGameFrame_Send__deps: ['$ChangGameFrame'],
  ChangGameFrame_Send: function (messagePtr) {
    var lib = ChangGameFrame;
    if (!lib.frame || !lib.frame.contentWindow) {
      return;
    }

    var message;
    try {
      message = JSON.parse(UTF8ToString(messagePtr));
    } catch (e) {
      return;
    }

    lib.frame.contentWindow.postMessage(message, lib.origin);
  },

  ChangGameFrame_Close__deps: ['$ChangGameFrame'],
  ChangGameFrame_Close: function () {
    ChangGameFrame.close();
  },

  ChangGameFrame_Navigate: function (urlPtr) {
    location.assign(UTF8ToString(urlPtr));
  },

  ChangGameFrame_GetPageUrl__deps: ['$ChangGameFrame'],
  ChangGameFrame_GetPageUrl: function () {
    return ChangGameFrame.newString(location.origin + location.pathname + location.search);
  },

  ChangGameFrame_GetDevicePixelRatio: function () {
    return window.devicePixelRatio || 1;
  },

  ChangGameFrame_IsTelegramStored: function () {
    try {
      return sessionStorage.getItem('chang-telegram') === '1' ? 1 : 0;
    } catch (e) {
      return 0;
    }
  },

  ChangGameFrame_GetStartHash__deps: ['$ChangGameFrame'],
  ChangGameFrame_GetStartHash: function () {
    return ChangGameFrame.newString(window.changStartHash || '');
  },

  ChangGameFrame_TakeReturnRequest__deps: ['$ChangGameFrame'],
  ChangGameFrame_TakeReturnRequest: function () {
    var request = window.changReturnRequest || '';
    window.changReturnRequest = '';
    return ChangGameFrame.newString(request);
  },
};

autoAddDeps(ChangGameFrameLib, '$ChangGameFrame');
mergeInto(LibraryManager.library, ChangGameFrameLib);
