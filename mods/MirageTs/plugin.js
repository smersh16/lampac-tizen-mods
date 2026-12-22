(function () {
  'use strict';

  // Плагин Mirage: при закрытии плеера в Lampa сообщает серверу, чтобы он сразу закрыл
  // браузерную сессию. Пауза не затрагивается (событие destroy при паузе не приходит).
  if (window.mirage_ts_plugin) return;
  window.mirage_ts_plugin = true;

  var host = '{localhost}';
  var mirage_playing = false;

  function isMirage(url) {
    return typeof url === 'string' && url.indexOf('/lite/mirage/') !== -1;
  }

  function notifyStop() {
    var url = host + '/lite/mirage/stop?t=' + Date.now();

    try {
      if (window.fetch) {
        fetch(url, { method: 'GET', keepalive: true, mode: 'no-cors' })['catch'](function () {});
        return;
      }
    } catch (e) {}

    try {
      new Image().src = url;
    } catch (e) {}
  }

  if (!window.Lampa || !Lampa.Player || !Lampa.Player.listener) return;

  Lampa.Player.listener.follow('start', function (data) {
    mirage_playing = !!(data && isMirage(data.url));
  });

  Lampa.Player.listener.follow('destroy', function () {
    if (!mirage_playing) return;
    mirage_playing = false;
    notifyStop();
  });
})();
