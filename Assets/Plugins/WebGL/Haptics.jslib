// Browser gamepad vibration through the Gamepad API (Chrome/Edge support vibrationActuator, incl. DualSense over USB/BT).
mergeInto(LibraryManager.library, {
  KfVibrate: function (weak, strong, ms) {
    try {
      var pads = navigator.getGamepads ? navigator.getGamepads() : [];
      for (var i = 0; i < pads.length; i++) {
        var p = pads[i];
        if (!p) continue;
        var a = p.vibrationActuator;
        if (a && a.playEffect) {
          a.playEffect(a.type || "dual-rumble", { startDelay: 0, duration: ms, weakMagnitude: Math.min(1, weak), strongMagnitude: Math.min(1, strong) });
        } else if (p.hapticActuators && p.hapticActuators.length && p.hapticActuators[0].pulse) {
          p.hapticActuators[0].pulse(Math.max(weak, strong), ms);
        }
      }
    } catch (e) {}
  }
});
