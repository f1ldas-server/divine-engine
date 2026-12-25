"""Exercise the actual desktop sample in an isolated 24-bit Xvfb display."""

import subprocess
import time
from pathlib import Path

from Xlib import X, display, protocol


def wait_for(process, check, description):
    deadline = time.monotonic() + 15
    while time.monotonic() < deadline:
        if process.poll() is not None:
            raise RuntimeError(f"Sample exited early with code {process.returncode}")
        result = check()
        if result:
            return result
        time.sleep(0.05)
    raise TimeoutError(f"Timed out waiting for {description}")


def find_window(root):
    for window in root.query_tree().children:
        if window.get_attributes().map_state == X.IsViewable and window.get_wm_name() == "Divine Engine":
            return window
    return None


def has_frame(window, width, height):
    geometry = window.get_geometry()
    if (geometry.width, geometry.height) != (width, height):
        return False
    # Xvfb on the x64 runner stores pixels in BGR order with a padding byte.
    pixel = window.get_image(width - 1, height - 1, 1, 1, X.ZPixmap, 0xFFFFFF)
    return pixel.data[:3] == bytes((32, 18, 10))


def main():
    sample = Path("samples/Divine.Window/bin/Release/net10.0/Divine.Window.dll")
    server = display.Display()
    try:
        with subprocess.Popen(["dotnet", str(sample)]) as process:
            try:
                window = wait_for(process, lambda: find_window(server.screen().root), "window creation")
                wait_for(process, lambda: has_frame(window, 1280, 720), "initial OpenGL frame")
                window.configure(width=1344, height=768)
                server.sync()
                wait_for(process, lambda: has_frame(window, 1344, 768), "new pixels after resize")

                window.send_event(protocol.event.ClientMessage(
                    window=window,
                    client_type=server.intern_atom("WM_PROTOCOLS"),
                    data=(32, [server.intern_atom("WM_DELETE_WINDOW"), X.CurrentTime, 0, 0, 0]),
                ))
                server.flush()
                if process.wait(timeout=10) != 0:
                    raise RuntimeError(f"Window close returned {process.returncode}")
                print("Verified initial frame, resize, redraw and clean window close.")
            finally:
                if process.poll() is None:
                    process.kill()
    finally:
        server.close()


if __name__ == "__main__":
    main()
