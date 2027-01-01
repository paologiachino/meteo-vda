"""One-off look at how the region's site gives snow, wind and missing values.

Not part of the service. It sends at most MAX_REQUESTS requests to a public site,
one at a time with a pause: run it only with the owner's explicit yes.

    python3 scripts/probe-source.py

The answers go to probe-output/, which git ignores, without the session's token
and cookies. What the probe of 2026-11-22 found already is not asked again.
"""
import html
import http.cookiejar
import json
import pathlib
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from datetime import datetime, timedelta, timezone

BASE = "https://presidi2.regione.vda.it"
CLIENT = "weather-station-probe/1.0"
MAX_REQUESTS = 5
PAUSE_SECONDS = 5
SNOW, WIND = {8}, {10, 11}

# Places high enough to measure snow, by a piece of their name: the list of
# stations does not say what each one measures. At most three are tried.
LIKELY = ("Goillet", "Valnontey", "Grande T", "Eselbode", "Weissmatten", "Orvieille")
MAX_TRIES = 3


class Refused(Exception):
    pass


def find_token(page):
    found = re.search(r"X-CSRF-Token'\s*,\s*'([0-9a-fA-F]+)'", page)
    return found.group(1) if found else None


def looks_like_data(content_type, body):
    """A login or error page also comes with status 200, and the content type is not to be trusted."""
    del content_type
    try:
        answer = json.loads(body)
    except ValueError:
        return False
    return isinstance(answer, dict) and answer.get("res") == "OK" and isinstance(answer.get("data"), list)


def scrub(text, secrets):
    for secret in filter(None, secrets):
        text = text.replace(secret, "<removed>")
    return text


def stations(page):
    """(id, name, network) of each row of the table."""
    rows = re.findall(r'<tr[^>]*\bdata-id="(\d+)"[^>]*>(.*?)</tr>', page, re.S)
    cells = [(int(i), [html.unescape(re.sub(r"<[^>]+>", "", c)).strip() for c in re.findall(r"<td[^>]*>(.*?)</td>", row, re.S)])
             for i, row in rows]
    return [(i, c[1], c[2]) for i, c in cells if len(c) >= 3]


def describe(parameter):
    values = parameter["station_param_values"] or []
    instants = [v[0] for v in values]
    numbers = [v[1] for v in values if isinstance(v[1], (int, float))]
    return {
        "id": parameter["parameter_id"],
        "name": parameter["parameter_name"],
        "unit": parameter["parameter_unit"],
        "treatment": parameter["parameter_treatment"],
        "cadence_min": parameter["station_param_cadence_min"],
        "points": len(values),
        "nulls": sum(v[1] is None for v in values),
        "not_numbers": sorted({repr(v[1]) for v in values if v[1] is not None and not isinstance(v[1], (int, float))})[:5],
        "missing_hours": sum(max(0, (b - a) // 3_600_000 - 1) for a, b in zip(instants, instants[1:])),
        "min": min(numbers, default=None),
        "max": max(numbers, default=None),
        "first": instant(instants[0]) if instants else None,
        "last": instant(instants[-1]) if instants else None,
        "cumulative": bool(parameter.get("station_param_values_cum")),
    }


def instant(milliseconds):
    return datetime.fromtimestamp(milliseconds / 1000, timezone.utc).strftime("%Y-%m-%dT%H:%MZ")


class Site:
    def __init__(self, base, folder, pause):
        self.base, self.folder, self.pause = base, folder, pause
        self.jar = http.cookiejar.CookieJar()
        self.opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(self.jar))
        self.token = None
        self.sent = 0

    def ask(self, name, path, form=None):
        if self.sent == MAX_REQUESTS:
            raise Refused(f"the limit of {MAX_REQUESTS} requests is reached")
        if self.sent:
            self.pause(PAUSE_SECONDS)
        self.sent += 1

        headers = {"User-Agent": CLIENT}
        if form:
            headers |= {"X-Requested-With": "XMLHttpRequest", "X-CSRF-Token": self.token}
        request = urllib.request.Request(self.base + path, urllib.parse.urlencode(form).encode() if form else None, headers)
        start = time.monotonic()
        try:
            with self.opener.open(request, timeout=60) as response:
                body, status = response.read().decode("utf-8", "replace"), response.status
                content_type = response.headers.get("Content-Type", "")
        except (urllib.error.URLError, TimeoutError) as error:
            raise Refused(f"{name}: {error}") from None
        print(f"{self.sent}. {name}: status {status}, {len(body.encode())} bytes, {time.monotonic() - start:.1f} s")

        if not form:
            self.token = find_token(body)
        saved = scrub(body, [self.token, *(c.value for c in self.jar)])
        (self.folder / f"{self.sent}-{name}.{'json' if form else 'html'}").write_text(saved, encoding="utf-8")
        if form and not looks_like_data(content_type, body):
            raise Refused(f"{name}: not data, it starts with {saved[:120]!r}")
        if not form and not self.token:
            raise Refused(f"{name}: a page without a token")
        return json.loads(body)["data"] if form else body

    def hourly(self, name, station, days):
        now = datetime.now(timezone.utc)
        data = self.ask(name, "/str_dataview_get_allparams_data", {
            "id": station,
            "aggr": "hh",
            "from": (now - timedelta(days=days)).strftime("%Y-%m-%d %H:00:00"),
            "to": now.strftime("%Y-%m-%d %H:00:00"),
        })
        for parameter in data:
            print("   ", json.dumps(describe(parameter), ensure_ascii=False))
        return {p["parameter_id"] for p in data}


def run(base, folder, pause):
    folder.mkdir(parents=True, exist_ok=True)
    site = Site(base, folder, pause)
    try:
        found = stations(site.ask("stations", "/str_dataview"))
        print(f"   {len(found)} stations")
        likely = [s for piece in LIKELY for s in found if piece.lower() in s[1].lower()][:MAX_TRIES]
        for number, name, network in likely:
            print(f"   trying {number}, {name} ({network})")
            measured = site.hourly(f"{number}-3-days", number, 3)
            if measured & SNOW and measured & WIND:
                site.hourly(f"{number}-365-days", number, 365)
                return 0
        print("No station with snow and wind among those tried: choose others from the list in the output.")
    except Refused as refusal:
        print(f"Refused, stopping: {refusal}")
    return 1


if __name__ == "__main__":
    sys.exit(run(BASE, pathlib.Path(__file__).resolve().parent.parent / "probe-output", time.sleep))
