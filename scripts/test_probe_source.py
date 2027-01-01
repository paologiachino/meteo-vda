"""Tests of probe-source.py on made-up text and a fake site on this machine. Run: python3 scripts/test_probe_source.py"""
import contextlib
import http.server
import importlib.util
import io
import json
import pathlib
import tempfile
import threading
import unittest

spec = importlib.util.spec_from_file_location("probe", pathlib.Path(__file__).with_name("probe-source.py"))
probe = importlib.util.module_from_spec(spec)
spec.loader.exec_module(probe)

TOKEN = "0123456789abcdef0123456789abcdef01234567"  # made up
COOKIE = "made-up-cookie-value"
HOUR = 3_600_000


def page(*stations):
    rows = "".join(
        f'<tr data-id="{i}" data-idx="0"><td><a href="/s/{i}">{i}</a></td><td><a href="/s/{i}">{name}</a></td><td>CF</td></tr>'
        for i, name in stations)
    return (f"<script>jqXHR.setRequestHeader('X-CSRF-Token', '{TOKEN}');</script>"
            f'<table id="table-stations"><tbody>{rows}</tbody></table>')


def parameter(number, values):
    return {"parameter_id": number, "parameter_name": f"p{number}", "parameter_unit": "u", "parameter_treatment": "avg",
            "station_param_cadence_min": 10, "station_param_values": values, "station_param_values_cum": None}


class FakeSite:
    """Answers like the source: a page, then data for whoever sends the page's token and cookie."""

    def __init__(self, stations, answer):
        self.requests = []
        site = self

        class Handler(http.server.BaseHTTPRequestHandler):
            def do_GET(self):
                site.requests.append(("GET", self.path, dict(self.headers), ""))
                self.reply("text/html", page(*stations))

            def do_POST(self):
                body = self.rfile.read(int(self.headers["Content-Length"])).decode()
                site.requests.append(("POST", self.path, dict(self.headers), body))
                known = self.headers["X-CSRF-Token"] == TOKEN and COOKIE in (self.headers["Cookie"] or "")
                self.reply(*(answer(body) if known else ("application/json", '{"res":"ERROR csrf check failed","status":403}')))

            def reply(self, content_type, body):
                data = body.encode()
                self.send_response(200)
                self.send_header("Content-Type", content_type)
                self.send_header("Set-Cookie", f"session={COOKIE}")
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                self.wfile.write(data)

            def log_message(self, *args):
                pass

        self.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        self.base = f"http://127.0.0.1:{self.server.server_port}"

    def __enter__(self):
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        return self

    def __exit__(self, *_):
        self.server.shutdown()
        self.server.server_close()


def run(site):
    """The exit code, what was printed, the files saved and the pauses made."""
    pauses, output = [], io.StringIO()
    with tempfile.TemporaryDirectory() as folder:
        with contextlib.redirect_stdout(output):
            code = probe.run(site.base, pathlib.Path(folder), pauses.append)
        files = {f.name: f.read_text() for f in pathlib.Path(folder).iterdir()}
    return code, output.getvalue(), files, pauses


class Functions(unittest.TestCase):
    def test_find_token(self):
        self.assertEqual(TOKEN, probe.find_token(page()))
        self.assertIsNone(probe.find_token("<html>Login</html>"))

    def test_looks_like_data(self):
        self.assertTrue(probe.looks_like_data("application/json; charset=utf-8", '{"res":"OK","data":[]}'))
        self.assertTrue(probe.looks_like_data("text/html", '{"res":"OK","data":[]}'))  # the label does not matter
        for body in ("<html>Login</html>", '{"res":"ERROR csrf check failed","status":403}', "", "[]", '{"res":"OK"}'):
            self.assertFalse(probe.looks_like_data("application/json", body), body)

    def test_scrub(self):
        text = probe.scrub(f"a {TOKEN} b {COOKIE} c {TOKEN}", [TOKEN, COOKIE, ""])
        self.assertEqual("a <removed> b <removed> c <removed>", text)

    def test_stations(self):
        self.assertEqual([(1, "Aosta", "CF"), (2, "Cogne & co", "CF")], probe.stations(page((1, "Aosta"), (2, "Cogne &amp; co"))))

    def test_describe_counts_what_is_missing(self):
        described = probe.describe(parameter(8, [[0, 1.5], [HOUR, None], [4 * HOUR, -2]]))
        self.assertEqual((3, 1, 2, -2, 1.5), tuple(described[k] for k in ("points", "nulls", "missing_hours", "min", "max")))
        self.assertEqual(0, probe.describe(parameter(8, []))["points"])


class Run(unittest.TestCase):
    STATIONS = [(1, "Aosta - Piazza Plouves"), (2, "Valtournenche - Goillet"), (3, "Cogne - Valnontey"), (4, "La Thuile - Grande Tete")]

    def test_stops_at_the_first_station_with_snow_and_wind(self):
        def answer(body):
            numbers = [1, 8, 10, 11] if "id=3&" in body else [1]
            return "application/json", json.dumps({"res": "OK", "data": [parameter(n, [[0, 1]]) for n in numbers]})

        with FakeSite(self.STATIONS, answer) as site:
            code, output, files, pauses = run(site)

        self.assertEqual(0, code, output)
        self.assertEqual(["GET", "POST", "POST", "POST"], [r[0] for r in site.requests])
        self.assertIn("id=3&", site.requests[-1][3])  # the year, for the station that has both
        self.assertEqual([5, 5, 5], pauses)
        self.assertEqual(4, len(files))
        for text in [output, *files.values()]:
            self.assertNotIn(TOKEN, text)
            self.assertNotIn(COOKIE, text)

    def test_never_more_than_five_requests(self):
        with FakeSite(self.STATIONS + [(5, "Gressoney - Eselbode")], lambda _: ("application/json", '{"res":"OK","data":[]}')) as site:
            code, output, _, _ = run(site)

        self.assertEqual(1, code)
        self.assertLessEqual(len(site.requests), probe.MAX_REQUESTS)
        self.assertIn("No station with snow and wind", output)

    def test_stops_at_the_first_refusal(self):
        with FakeSite(self.STATIONS, lambda _: ("text/html", "<html>Login</html>")) as site:
            code, output, _, _ = run(site)

        self.assertEqual((1, 2), (code, len(site.requests)))
        self.assertIn("Refused", output)

    def test_says_nothing_personal(self):
        with FakeSite(self.STATIONS, lambda _: ("text/html", "")) as site:
            run(site)

        self.assertEqual({probe.CLIENT}, {r[2]["User-Agent"] for r in site.requests})
        self.assertNotRegex(probe.CLIENT, "@|http")


if __name__ == "__main__":
    unittest.main()
