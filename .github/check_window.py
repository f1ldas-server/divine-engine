"""Exercise the actual desktop sample in an isolated 24-bit Xvfb display."""

import json
import os
import re
import subprocess
import tempfile
import time
from pathlib import Path

from Xlib import X, XK, display, protocol
from Xlib.ext import xtest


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
        if window.get_attributes().map_state == X.IsViewable and (window.get_wm_name() or "").startswith("Divine Engine"):
            return window
    return None


def pixel_matches(window, x, y, expected):
    # Xvfb on the x64 runner stores pixels in BGR order with a padding byte.
    pixel = window.get_image(x, y, 1, 1, X.ZPixmap, 0xFFFFFF)
    return all(abs(actual - target) <= 2 for actual, target in zip(pixel.data[:3], expected))


def has_frame(window, width, height, *, gem=False, textured=False):
    geometry = window.get_geometry()
    if (geometry.width, geometry.height) != (width, height):
        return False
    def matches(x, y, expected):
        return pixel_matches(window, x, y, expected)

    # The centroid interpolates all three vertex colors equally. Check the right
    # edge at mid-height too, so a missing aspect correction can't pass.
    x, y = width // 2, height // 2
    side = min(width, height)
    if textured:
        # Sun, lake reflection and right edge (a mountain on the wider gem).
        return (matches(x, y - side // 10, (152, 236, 255))
                and matches(x, y + side // 20, (144, 113, 255))
                and matches(x + side // 4, y, (75, 25, 23) if gem else (32, 18, 10)))
    if gem:
        # Sample the centroids of the two outer crown faces and the last
        # lower face. They require both shared vertices and the final indices.
        def facet(u, v, bgr):
            return matches(int(x + side * u / 2), int(y - side * v / 2), bgr)

        return (facet(-1.7 / 3, 0.92 / 3, (225, 129, 51))
                and facet(1.7 / 3, 0.92 / 3, (228, 111, 182))
                and facet(0.40, -0.37 / 3, (228, 70, 160))
                and matches(x, y + int(side * 0.44), (32, 18, 10)))

    return (matches(width - 1, height - 1, (32, 18, 10))
            and matches(x, y, (245, 132, 119))
            and matches(x + side // 4, y, (32, 18, 10)))


def check_input(server, window, process):
    server.xfixes_query_version()
    window.set_input_focus(X.RevertToParent, X.CurrentTime)
    window.warp_pointer(200, 200)
    server.sync()

    def cursor():
        return server.xfixes_get_cursor_image(window)

    def expect_cursor(x, y):
        def matches():
            image = cursor()
            return (image.width, image.height, image.xhot, image.yhot) == (32, 32, x, y) and any(image.cursor_image)
        wait_for(process, matches, f"Moga White cursor with hotspot ({x}, {y})")

    def send(kind, code):
        xtest.fake_input(server, kind, code)
        server.sync()

    def key(name):
        return server.keysym_to_keycode(XK.string_to_keysym(name))

    def tap(name):
        send(X.KeyPress, key(name))
        send(X.KeyRelease, key(name))

    def expect_rate(mode, maximum=None):
        def matches():
            title = window.get_wm_name() or ""
            match = re.fullmatch(r"Divine Engine \| (\d+\.\d) FPS \| (\d+\.\d+) ms \| (.+)", title)
            if not match or match[3] != mode:
                return False
            fps = float(match[1])
            if maximum and (fps > maximum or float(match[2]) < 1000 / maximum - 0.01):
                raise AssertionError(f"Frame cap exceeded: {title}")
            return fps > 0

        wait_for(process, matches, f"frame statistics in {mode} mode")

    tap("m")
    wait_for(process, lambda: has_frame(window, 1344, 768, gem=True), "indexed gem")
    tap("t")
    wait_for(process, lambda: has_frame(window, 1344, 768, gem=True, textured=True), "textured gem")
    tap("m")
    wait_for(process, lambda: has_frame(window, 1344, 768, textured=True), "textured triangle")
    tap("t")
    wait_for(process, lambda: has_frame(window, 1344, 768), "original triangle")
    print("Verified sunset orientation, texture switching and reuse on both meshes.")
    print("Verified indexed gem facets and switching back to the triangle.")

    # Sample the two sun discs, then use the solid faces to check camera movement.
    tap("c")
    wait_for(process, lambda: pixel_matches(window, 576, 385, (152, 236, 255))
             and pixel_matches(window, 820, 360, (134, 142, 133)), "perspective sunset cube")
    tap("2")
    wait_for(process, lambda: pixel_matches(window, 576, 385, (122, 201, 224))
             and pixel_matches(window, 672, 384, (156, 140, 16)), "lagoon material")
    tap("3")
    wait_for(process, lambda: pixel_matches(window, 576, 385, (13, 57, 245))
             and pixel_matches(window, 672, 384, (11, 79, 255)), "magma material")
    tap("t")
    wait_for(process, lambda: pixel_matches(window, 672, 384, (26, 82, 255)), "solid magma")
    tap("2")
    wait_for(process, lambda: pixel_matches(window, 672, 384, (209, 224, 38)), "solid lagoon")
    tap("1")

    def initial_view(width=1344):
        x = width // 2
        return (window.get_geometry().width == width
                and pixel_matches(window, x, 384, (255, 255, 255))
                and pixel_matches(window, x + 148, 360, (224, 153, 133))
                and pixel_matches(window, x, 238, (255, 242, 217))
                and pixel_matches(window, x - 282, 384, (32, 18, 10)))

    wait_for(process, initial_view, "three visible cube faces")

    def tower_counts():
        match = re.search(r"Instances (\d+)/441 \| Draws (\d+)/(\d+)$", window.get_wm_name() or "")
        if not match or match[1] != match[3]:
            return -1, -1
        return int(match[1]), int(match[2])

    def tower_frame(width=1344):
        return window.get_image(0, 0, width, 768, X.ZPixmap, 0xFFFFFF).data

    def batched(limit):
        count, calls = tower_counts()
        return count if calls == 1 and 0 < count < limit else None

    tap("v")
    submitted = wait_for(process, lambda: batched(441), "culled tower batch")
    frame = tower_frame()
    if len(set(frame[::4])) < 16:
        raise AssertionError("Expected a visible city")

    # Same camera and tower IDs in all four combinations of instancing and culling.
    for key_name, instances, draws in (("i", submitted, submitted), ("f", 441, 441),
                                       ("i", 441, 1), ("f", submitted, 1)):
        tap(key_name)
        wait_for(process, lambda: tower_counts() == (instances, draws), f"{instances} towers in {draws} draws")
        if frame != tower_frame():
            raise AssertionError(f"Image changed with {instances} towers in {draws} draws")

    window.configure(width=576, height=768)
    server.sync()
    narrow = wait_for(process, lambda: batched(submitted), "narrower tower batch")
    portrait = tower_frame(576)
    tap("i")
    wait_for(process, lambda: tower_counts() == (narrow, narrow), "individual portrait draws")
    if portrait != tower_frame(576):
        raise AssertionError("Instancing changed the portrait image")
    tap("i")
    wait_for(process, lambda: tower_counts() == (narrow, 1), "restored instancing")
    print(f"Verified culling: {submitted}/441 towers, {narrow} towers in portrait.")
    print(f"Verified instancing: 1 draw for {submitted}, 441 and {narrow} towers, identical pixels.")
    window.configure(width=1344, height=768)
    server.sync()
    tap("v")
    wait_for(process, initial_view, "restored cube")

    def globe_counts():
        match = re.search(r"Instances (\d+)/109 \| Draws (\d+)/\d+ \| Triangles (\d+)/(\d+)$",
                          window.get_wm_name() or "")
        return tuple(map(int, match.groups())) if match else (0, 0, 0, 0)

    def center_color():
        return tuple(window.get_image(672, 384, 1, 1, X.ZPixmap, 0xFFFFFF).data[:3])

    tap("g")
    wait_for(process, lambda: globe_counts()[1] == 3, "three active globe detail levels")
    bodies, _, automatic, full = globe_counts()
    if not 0 < automatic < full == bodies * 9024:
        raise AssertionError(f"Unexpected globe counts: {globe_counts()}")
    original = center_color()
    tap("d")
    wait_for(process, lambda: globe_counts() == (bodies, 1, full, full), "full detail")
    if center_color() != original:
        raise AssertionError("The nearby globe changed at full detail")
    tap("d")
    wait_for(process, lambda: globe_counts()[2] == automatic, "automatic detail")
    tap("b")
    wait_for(process, lambda: center_color()[1] > center_color()[0] > center_color()[2], "fine mesh in mint")
    for _ in range(6):
        send(X.ButtonPress, 5)
        send(X.ButtonRelease, 5)
    wait_for(process, lambda: globe_counts()[1] == 2 and center_color()[2] > center_color()[1] > center_color()[0],
             "medium mesh in amber")
    for _ in range(9):
        send(X.ButtonPress, 5)
        send(X.ButtonRelease, 5)
    wait_for(process, lambda: globe_counts() == (109, 1, 109 * 224, 109 * 9024)
             and center_color()[0] > center_color()[2] > center_color()[1], "coarse meshes in violet")
    print(f"Verified LOD: {automatic}/{full} triangles at reset, {109 * 224} far, three mesh levels and full detail.")
    tap("r")
    wait_for(process, lambda: globe_counts()[2] == automatic, "globe reset")
    tap("b")
    wait_for(process, lambda: center_color() == original, "restored globe shading")
    def scroll_wheel(steps):
        button = 4 if steps > 0 else 5
        for _ in range(abs(steps)):
            send(X.ButtonPress, button)
            send(X.ButtonRelease, button)

    def horizon():
        blue, green, red = window.get_image(672, 77, 1, 1, X.ZPixmap, 0xFFFFFF).data[:3]
        b, g, r = center_color()
        return blue > 180 and blue > red + 55 and g > r and g > b

    def inside():
        blue, green, red = center_color()
        return red > 230 and green > 155 and blue < 180

    scroll_wheel(13)
    wait_for(process, lambda: globe_counts()[0] == 0 and min(center_color()) > 135, "cloud layer")
    scroll_wheel(11)
    wait_for(process, horizon, "terrain and sky below the clouds")
    scroll_wheel(7)
    wait_for(process, inside, "core through the cutaway")
    tap("p")
    wait_for(process, lambda: inside() and window.get_image(134, 384, 1, 1, X.ZPixmap, 0xFFFFFF).data[2] > 230,
             "automatic descent toward the core")
    scroll_wheel(-40)
    wait_for(process, lambda: globe_counts()[0] > 0, "back to orbit")
    tap("r")
    wait_for(process, lambda: globe_counts()[2] == automatic and center_color() == original, "restored orbit")
    print("Verified descent through clouds, surface horizon, interior, automatic flight and return to orbit.")
    tap("g")
    wait_for(process, initial_view, "cube after globe")

    def lit_view():
        return (pixel_matches(window, 494, 431, (152, 171, 255))
                and pixel_matches(window, 820, 430, (255, 255, 81))
                and pixel_matches(window, 672, 238, (255, 234, 224))
                and pixel_matches(window, 323, 565, (46, 47, 69))
                and pixel_matches(window, 992, 542, (46, 34, 12)))

    tap("l")
    wait_for(process, lit_view, "warm and cool lights on the cube and floor")
    tap("h")
    wait_for(process, lambda: pixel_matches(window, 992, 542, (62, 51, 39)), "unshadowed floor")
    tap("h")
    wait_for(process, lit_view, "blue lamp still visible inside the sun shadow")
    tap("p")
    wait_for(process, lambda: not pixel_matches(window, 494, 431, (152, 171, 255))
             and not pixel_matches(window, 992, 542, (46, 34, 12)), "moving lights and shadows")
    tap("r")
    wait_for(process, lit_view, "reset light positions")
    tap("l")
    wait_for(process, initial_view, "restored unlit cube")
    print("Verified shadow toggle, colored fill, movement and reset.")
    print("Verified light colors, floor illumination, movement, reset and unlit mode.")

    # Keep height fixed. Changing aspect should preserve the projected cube size.
    for width in (576, 1344):
        window.configure(width=width, height=768)
        server.sync()
        wait_for(process, lambda: initial_view(width), f"camera aspect at width {width}")
    for _ in range(3):
        send(X.ButtonPress, 4)
        send(X.ButtonRelease, 4)
    wait_for(process, lambda: pixel_matches(window, 390, 384, (255, 255, 255)), "camera zoom")
    send(X.KeyPress, key("Right"))
    try:
        wait_for(process, lambda: pixel_matches(window, 672, 384, (224, 153, 133)), "camera orbit")
    finally:
        send(X.KeyRelease, key("Right"))
    tap("r")
    wait_for(process, initial_view, "camera reset")
    # Replace the shared texture on unit zero just before returning to 2D.
    tap("3")
    tap("t")
    wait_for(process, lambda: pixel_matches(window, 672, 384, (11, 79, 255)), "restored magma")
    tap("c")
    wait_for(process, lambda: has_frame(window, 1344, 768), "restored 2D triangle")
    tap("t")
    wait_for(process, lambda: has_frame(window, 1344, 768, textured=True), "restored 2D sunset")
    tap("t")
    wait_for(process, lambda: has_frame(window, 1344, 768), "plain triangle")
    print("Verified three materials, solid tints and texture rebinding between 3D and 2D.")
    print("Verified perspective, occlusion, portrait resize, zoom, orbit, reset and return to 2D.")

    def physics_scene():
        # Exclude the colored legend so the actual wireframes and vectors must be visible.
        return window.get_image(0, 120, 1344, 540, X.ZPixmap, 0xFFFFFF).data

    amber = bytes((92, 189, 255))
    coral = bytes((126, 99, 255))
    tap("F3")
    wait_for(process, lambda: physics_scene().count(amber) > 100, "pendulum connections")
    tap("space")
    wait_for(process, lambda: amber in window.get_image(200, 30, 120, 28, X.ZPixmap, 0xFFFFFF).data,
             "paused physics label")
    tap("r")
    wait_for(process, lambda: coral not in physics_scene(), "reset before first contact")
    tap("n")
    wait_for(process, lambda: physics_scene().count(coral) > 40, "contact normals after one step")
    paused = tower_frame()
    time.sleep(0.15)
    if tower_frame() != paused:
        raise AssertionError("Single stepping did not leave the simulation paused")
    tap("j")
    wait_for(process, lambda: amber not in physics_scene(), "hidden joint lines")
    tap("c")
    wait_for(process, lambda: coral not in physics_scene(), "hidden contact normals")
    front = physics_scene()
    tap("Right")
    wait_for(process, lambda: physics_scene() != front, "orbit while paused")
    tap("F3")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from physics to the triangle")
    print("Verified physics wireframes, pause, reset, single step, contacts, joint visibility and orbit.")

    def noise_region():
        return window.get_image(512, 304, 320, 160, X.ZPixmap, 0xFFFFFF).data

    def grayscale_region():
        pixels = noise_region()
        return pixels if pixels[0::4] == pixels[1::4] == pixels[2::4] else None

    tap("F4")
    wait_for(process, lambda: pixel_matches(window, 46, 50, (204, 230, 83)), "noise view")
    initial = noise_region()
    if len(set(initial[0::4])) < 32 or grayscale_region():
        raise AssertionError("Expected varied, colored noise relief")
    tap("Right")
    wait_for(process, lambda: noise_region() != initial, "new noise seed")
    tap("Left")
    wait_for(process, lambda: noise_region() == initial, "repeatable noise seed")
    tap("space")
    gray = wait_for(process, grayscale_region, "grayscale noise field")
    tap("Down")
    wait_for(process, lambda: noise_region() != gray, "reduced octave count")
    tap("r")
    wait_for(process, lambda: noise_region() == initial, "original noise settings")
    tap("F4")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from noise to the triangle")
    print("Verified noise relief, seed repeatability, grayscale, octave changes and reset.")

    # Inspect the markers in the first and last columns, away from the counters.
    tap("F5")
    wait_for(process, lambda: pixel_matches(window, 66, 138, amber)
             and pixel_matches(window, 1137, 138, amber), "initial terrain chunks")
    origin = noise_region()
    tap("Right")
    wait_for(process, lambda: pixel_matches(window, 66, 138, (204, 230, 83))
             and pixel_matches(window, 1137, 138, amber)
             and noise_region() != origin, "retained and new columns after movement")
    moved = noise_region()
    tap("g")
    wait_for(process, lambda: noise_region() != moved, "hidden chunk grid")
    tap("space")
    wait_for(process, grayscale_region, "grayscale chunks without grid lines")
    tap("r")
    wait_for(process, lambda: noise_region() == origin, "repeatable terrain chunk reset")
    tap("F5")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from chunks to the triangle")
    print("Verified terrain chunk movement, reuse markers, grid toggle, grayscale and reset.")

    def terrain_region():
        return window.get_image(352, 224, 640, 320, X.ZPixmap, 0xFFFFFF).data

    def terrain_counts():
        match = re.search(r"Triangles (\d+)/(\d+)$", window.get_wm_name() or "")
        return tuple(map(int, match.groups())) if match else None

    tap("F6")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (204, 230, 83)), "terrain mesh view")
    automatic, full = wait_for(process, terrain_counts, "terrain triangle counts")
    if not 0 < automatic < full or full % 8192 != 0:
        raise AssertionError(f"Unexpected terrain counts: {automatic}/{full}")
    surface = terrain_region()
    if len(set(surface[0::4])) < 32 or surface[0::4] == surface[2::4]:
        raise AssertionError("Expected shaded terrain")
    tap("p")
    wait_for(process, lambda: pixel_matches(window, 46, 84, (204, 230, 83))
             and pixel_matches(window, 505, 84, (86, 183, 255)), "precision marker and readout")
    wait_for(process, lambda: terrain_region() == surface, "unchanged terrain at 150 billion metres")

    def centered():
        return pixel_matches(window, 414, 693, (204, 230, 83))

    def offset():
        return pixel_matches(window, 414, 693, (86, 183, 255))

    tap("Right")
    wait_for(process, lambda: offset() and terrain_region() != surface, "64 m from the origin")
    before_shift = terrain_region()
    tap("o")
    wait_for(process, centered, "manual recenter")
    # Allow subpixel rounding in the translated camera and shadow matrices.
    error = sum(abs(a - b) for a, b in zip(before_shift, terrain_region()))
    if error > 640 * 320 * 3:
        raise AssertionError("Terrain changed during a stationary origin shift")
    tap("Right")
    wait_for(process, offset, "first chunk after recenter")
    tap("Right")
    wait_for(process, centered, "automatic shift at 128 m")
    print("Verified floating origin, stationary view and automatic recentering at 150 billion metres.")
    tap("r")
    wait_for(process, lambda: not pixel_matches(window, 46, 84, (204, 230, 83)) and terrain_region() == surface,
             "precision reset")
    tap("b")
    wait_for(process, lambda: terrain_region() != surface, "terrain level colors")
    levels = terrain_region()
    tap("d")
    wait_for(process, lambda: terrain_counts() == (full, full) and terrain_region() != levels,
             "all visible terrain at full detail")
    tap("d")
    wait_for(process, lambda: terrain_counts() == (automatic, full) and terrain_region() == levels,
             "automatic terrain selection restored")
    scroll_wheel(6)
    wait_for(process, lambda: terrain_counts() != (automatic, full), "terrain selection after zoom")
    tap("r")
    wait_for(process, lambda: terrain_counts() == (automatic, full) and terrain_region() == surface,
             "terrain history and colors reset")
    print(f"Verified automatic terrain detail at {automatic}/{full} triangles, full detail and zoom.")
    tap("space")
    wait_for(process, lambda: terrain_region() != surface, "terrain triangle lines")
    tap("space")
    wait_for(process, lambda: terrain_region() == surface, "shaded terrain restored")
    tap("g")
    wait_for(process, lambda: terrain_region() != surface, "terrain chunk boundaries")
    borders = terrain_region()
    tap("Right")
    wait_for(process, lambda: terrain_region() != borders, "move across terrain")
    tap("r")
    wait_for(process, lambda: terrain_region() == surface, "terrain mesh reset")
    tap("F6")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from terrain to the triangle")
    print("Verified terrain shading, triangle lines, boundaries, movement and reset.")

    tap("F7")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (86, 183, 255)), "spherical terrain view")
    # The window title can still show F6 counts until the next statistics update.
    full = 6 * 4 * 4 * 48 * 48 * 2
    wait_for(process, lambda: (terrain_counts() or (0, 0))[1] == full, "sphere triangle counts")
    automatic, _ = terrain_counts()
    if not 0 < automatic < full:
        raise AssertionError(f"Unexpected sphere counts: {automatic}/{full}")
    sphere = terrain_region()
    if len(set(sphere[2::4])) < 64:
        raise AssertionError("Expected varied spherical terrain")
    tap("a")
    wait_for(process, lambda: terrain_region() != sphere, "planet without atmospheric scattering")
    tap("a")
    wait_for(process, lambda: terrain_region() == sphere, "atmospheric scattering restored")

    def sky_color(y):
        pixels = window.get_image(656, y, 32, 12, X.ZPixmap, 0xFFFFFF).data
        return tuple(sum(pixels[i::4]) // (32 * 12) for i in (2, 1, 0))

    def blue_sky():
        r, g, b = sky_color(250)
        return b > g > r and b > r + 40 and b > 110

    def sunset():
        r, g, b = sky_color(408)
        return r > 195 and g > 110 and r > b + 65

    tap("h")
    wait_for(process, blue_sky, "blue daylight above the horizon")
    tap("t")
    wait_for(process, sunset, "warm sunset over the terrain")
    tap("t")
    wait_for(process, lambda: max(sky_color(408)) < 60, "planet shadow at night")
    tap("r")
    wait_for(process, lambda: terrain_counts() == (automatic, full) and terrain_region() == sphere,
             "daylight orbit restored")
    print("Verified atmosphere toggle, blue daylight, sunset and night at the horizon.")
    tap("d")
    wait_for(process, lambda: terrain_counts() == (full, full), "full sphere detail")
    tap("r")
    wait_for(process, lambda: terrain_counts() == (automatic, full) and terrain_region() == sphere,
             "automatic sphere detail")
    tap("b")
    wait_for(process, lambda: terrain_region() != sphere, "cube face colors")
    faces = terrain_region()
    tap("g")
    wait_for(process, lambda: terrain_region() != faces, "spherical patch grid")
    tap("r")
    wait_for(process, lambda: terrain_region() == sphere, "sphere overlays reset")
    tap("Right")
    wait_for(process, lambda: terrain_region() != sphere, "new planet seed")
    changed = terrain_region()
    tap("space")
    wait_for(process, lambda: terrain_region() != changed, "smooth reference sphere")
    tap("r")
    wait_for(process, lambda: terrain_region() == sphere, "repeatable spherical terrain")
    scroll_wheel(6)
    wait_for(process, lambda: terrain_region() != sphere, "zoom into spherical terrain")
    tap("F7")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from sphere to the triangle")
    print("Verified spherical terrain, detail, faces, boundaries, seed, relief, reset and zoom.")

    tap("F8")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (204, 230, 83)), "planet ocean")
    tap("n")
    wait_for(process, lambda: pixel_matches(window, 593, 730, (86, 183, 255)), "paused ocean")
    ocean = terrain_region()
    tap("Up")
    wait_for(process, lambda: terrain_region() != ocean, "higher sea level")
    tap("Down")
    wait_for(process, lambda: terrain_region() == ocean, "restored sea level")
    tap("n")
    wait_for(process, lambda: terrain_region() != ocean, "one ocean wave step")
    tap("l")
    wait_for(process, lambda: terrain_counts() == (101121, 101121), "local wave grid and ball")
    surface = terrain_region()
    tap("p")
    wait_for(process, lambda: terrain_region() != surface, "position-based fluid particles")
    tap("p")
    wait_for(process, lambda: terrain_region() == surface, "restored local surface")
    tap("space")
    tap("n")
    wait_for(process, lambda: terrain_region() != surface, "sphere drop and fluid step")
    tap("p")
    initial_particles = 981 * 24 * 16 * 2 + 1
    wait_for(process, lambda: terrain_counts() == (initial_particles, initial_particles), "coarse fluid")
    tap("Return")
    wait_for(process, lambda: (terrain_counts() or (0, 0))[0] > initial_particles, "impact refinement")
    tap("r")
    wait_for(process, lambda: terrain_counts() == (101121, 101121), "water reset")
    tap("F8")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from water to the triangle")
    print("Verified sea level, wave motion, local water, particle inspection and stepping.")

    def flight_marker(x):
        return pixel_matches(window, x, 34, (255, 244, 235))

    tap("F9")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (255, 213, 104)), "planet flight")
    # The first frame and reset both show the marker in orbit. Observe movement
    # first so the next Space press cannot land in the same input update as R.
    wait_for(process, lambda: not flight_marker(751), "initial flight motion")
    tap("r")
    wait_for(process, lambda: flight_marker(751), "flight at orbit")
    orbit = terrain_region()
    tap("space")
    wait_for(process, lambda: not flight_marker(751), "automatic descent")
    for _ in range(26):
        send(X.ButtonPress, 4)
        send(X.ButtonRelease, 4)
    wait_for(process, lambda: flight_marker(1045) and terrain_region() != orbit, "surface approach")
    r, g, b = sky_color(155)
    if not b > g > r:
        raise AssertionError(f"Expected daylight above the coast, got {r}, {g}, {b}")
    tap("t")
    wait_for(process, lambda: sky_color(155)[0] > r + 40, "sunset at the surface")
    tap("v")
    wait_for(process, lambda: not flight_marker(1045), "reverse from the surface")
    tap("r")
    wait_for(process, lambda: flight_marker(751), "return to orbit")
    tap("F9")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from flight to the triangle")
    print("Verified orbit, descent, surface daylight and sunset, reversal and flight reset.")

    tap("F10")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (255, 213, 104)), "astronomical rendering")
    system = terrain_region()
    tap("t")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (86, 183, 255)), "translated system")
    if terrain_region() != system:
        raise AssertionError("A common translation changed the rendered system")
    tap("2")
    wait_for(process, lambda: min(window.get_image(477, 334, 4, 4, X.ZPixmap, 0xFFFFFF).data[0::4]) > 200,
             "star above the horizon")
    tap("3")
    wait_for(process, lambda: min(sky_color(260)) > 130 and max(sky_color(380)) < 30,
             "bright crescent and dark foreground moon")
    scroll_wheel(3)
    wait_for(process, lambda: max(sky_color(260)) < 30, "zoom into the eclipse")
    tap("r")
    wait_for(process, lambda: pixel_matches(window, 46, 40, (255, 213, 104)) and terrain_region() == system,
             "astronomical view reset")
    tap("space")
    wait_for(process, lambda: terrain_region() != system, "orbital motion")
    tap("r")
    wait_for(process, lambda: terrain_region() == system, "restore orbital epoch")
    tap("F10")
    wait_for(process, lambda: has_frame(window, 1344, 768), "return from astronomy to the triangle")
    print("Verified astronomical translation, horizon, eclipse, zoom and reset.")

    expect_rate("VSync")
    for mode, limit in [("Cap 60", 60), ("Cap 144", 144), ("Uncapped", None), ("VSync", None)]:
        tap("F2")
        expect_rate(mode, limit)
    print("Verified FPS, frame time, 60 and 144 FPS caps, uncapped mode and return to VSync.")

    expect_cursor(8, 4)
    send(X.ButtonPress, 1)
    expect_cursor(12, 4)
    send(X.ButtonRelease, 1)
    expect_cursor(8, 4)
    send(X.KeyPress, key("F1"))
    expect_cursor(2, 11)
    send(X.KeyRelease, key("F1"))
    expect_cursor(8, 4)
    send(X.ButtonPress, 4)
    send(X.ButtonRelease, 4)
    expect_cursor(12, 4)
    for _ in range(5):
        send(X.ButtonPress, 4)
        send(X.ButtonRelease, 4)
    expect_cursor(16, 16)
    first = cursor().cursor_image
    wait_for(process, lambda: cursor().cursor_image != first, "animated Busy cursor")
    send(X.ButtonPress, 4)
    send(X.ButtonRelease, 4)
    expect_cursor(2, 11)
    first = cursor().cursor_image
    wait_for(process, lambda: cursor().cursor_image != first, "animated Working cursor")
    tap("Home")
    expect_cursor(8, 4)
    tap("Tab")
    wait_for(process, lambda: not any(cursor().cursor_image), "hidden cursor during capture")
    tap("Escape")
    expect_cursor(8, 4)
    tap("F2")
    expect_rate("Cap 60", 60)
    tap("Tab")
    wait_for(process, lambda: not any(cursor().cursor_image), "second capture")
    server.screen().root.set_input_focus(X.RevertToParent, X.CurrentTime)
    server.sync()
    expect_cursor(8, 4)
    print("Verified Moga White hotspots, animation, mouse, keyboard, wheel, capture, Escape and focus loss.")


def check_window(command, environment, *, exercise_input, expected_mode=None):
    server = display.Display()
    try:
        with subprocess.Popen(command, env=environment) as process:
            try:
                window = wait_for(process, lambda: find_window(server.screen().root), "window creation")
                wait_for(process, lambda: has_frame(window, 1280, 720), "initial shaded triangle")
                if expected_mode:
                    wait_for(process, lambda: (window.get_wm_name() or "").endswith(" | " + expected_mode),
                             f"startup in {expected_mode} mode")
                window.configure(width=1344, height=768)
                server.sync()
                wait_for(process, lambda: has_frame(window, 1344, 768), "new pixels after resize")

                if exercise_input:
                    check_input(server, window, process)

                window.send_event(protocol.event.ClientMessage(
                    window=window,
                    client_type=server.intern_atom("WM_PROTOCOLS"),
                    data=(32, [server.intern_atom("WM_DELETE_WINDOW"), X.CurrentTime, 0, 0, 0]),
                ))
                server.flush()
                if process.wait(timeout=10) != 0:
                    raise RuntimeError(f"Window close returned {process.returncode}")
                print("Verified shaded triangle, navy background, resize, redraw and clean window close.")
            finally:
                if process.poll() is None:
                    process.kill()
    finally:
        server.close()


def main():
    command = ["dotnet", "samples/Divine.Window/bin/Release/net10.0/Divine.Window.dll"]
    with tempfile.TemporaryDirectory() as root:
        environment = dict(os.environ, XDG_DATA_HOME=root)
        folder = Path(root) / "Divine.Engine" / "Logs"
        check_window(command, environment, exercise_input=True)
        session, = folder.glob("*.log")
        lines = session.read_text(encoding="utf-8").splitlines()
        expected = ["Initializing application.", "Application initialized.", "Application stopped cleanly."]
        if [line.partition("[Information] ")[2] for line in lines] != expected:
            raise AssertionError(f"Unexpected lifecycle log: {lines}")
        print("Verified one session log with startup, initialization and clean exit.")

        config = folder.parent / "window.json"
        if json.loads(config.read_text(encoding="utf-8"))["frameRateLimit"] != 60:
            raise AssertionError("F2 preference was not saved.")
        check_window(command, environment, exercise_input=False, expected_mode="Cap 60")
        invalid = b'{"width": -1, "frameRateLimit": 60}'
        config.write_bytes(invalid)
        check_window(command, environment, exercise_input=False, expected_mode="VSync")
        if config.read_bytes() != invalid:
            raise AssertionError("Invalid settings were overwritten.")
        config.unlink()
        print("Verified F2 persistence across launches and recovery without overwriting invalid settings.")

        for name, settings in [
            ("unsupported OpenGL", {"MESA_GL_VERSION_OVERRIDE": "2.1"}),
            ("missing display", {"DISPLAY": "", "WAYLAND_DISPLAY": "", "XDG_SESSION_TYPE": "x11"}),
        ]:
            existing = set(folder.glob("*.log"))
            result = subprocess.run(command, env=dict(environment, **settings),
                                    timeout=15, capture_output=True, text=True)
            if result.returncode != 1 or "[Error] Initialization failed." not in result.stderr:
                raise AssertionError(f"Expected a reported startup failure, got {result.returncode}: {result.stderr}")
            failure, = set(folder.glob("*.log")) - existing
            report = failure.read_text(encoding="utf-8")
            if "[Error] Initialization failed." not in report or "stopped cleanly" in report or "OnInitialize" not in report:
                raise AssertionError(f"Missing failure details: {report}")
            print(f"Verified initialization failure, stack trace, stderr and exit code 1 for {name}.")

        # A regular file in place of the application directory blocks log creation.
        blocked = Path(root) / "blocked"
        blocked.mkdir()
        (blocked / "Divine.Engine").touch()
        check_window(command, dict(environment, XDG_DATA_HOME=str(blocked)), exercise_input=False)
        print("Verified window startup and clean exit with unavailable file logging.")


if __name__ == "__main__":
    main()
