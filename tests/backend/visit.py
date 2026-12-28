"""Local, opt-in HTTP regression. Use only with a separately seeded loopback test DB.
Start the server with the same environment as this script. Creates new synthetic
records. Does not delete records or print credentials, patient fields or tokens.
"""
import datetime as dt
import http.cookiejar
import json
import os
import pathlib
import re
import secrets
import urllib.error
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from zoneinfo import ZoneInfo

HOST = "http://127.0.0.1:5198"
ROOT = pathlib.Path(__file__).resolve().parents[2]


class Client:
    def __init__(self, token=None):
        self.opener = urllib.request.build_opener(
            urllib.request.ProxyHandler({}),
            urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
        self.headers = {"Content-Type": "application/json"}
        if token:
            self.headers["Authorization"] = "Bearer " + token

    def call(self, path, method="GET", data=None, expect=200):
        payload = None if data is None else json.dumps(data).encode()
        request = urllib.request.Request(HOST + "/api/" + path, payload, self.headers, method=method)
        try:
            response = self.opener.open(request, timeout=15)
        except urllib.error.HTTPError as error:
            response = error
        body = response.read()
        if response.status not in (expect if isinstance(expect, tuple) else (expect,)):
            raise AssertionError(f"{method} {path.split('?')[0]} expected {expect} got {response.status}")
        if not body:
            return None
        return json.loads(body) if "json" in response.headers.get("Content-Type", "") else body

    def lose_response(self, path, method, data):
        # Simulate a client disconnect after receiving headers. Discard the
        # entire result so the caller must retry without knowing the outcome.
        request = urllib.request.Request(HOST + "/api/" + path, json.dumps(data).encode(), self.headers, method=method)
        self.opener.open(request, timeout=15).close()

    def portal(self, role, credentials):
        page = role.lower().replace("receptionist", "reception")
        html = self.opener.open(f"{HOST}/{page}/login").read().decode()
        assert re.findall('href="/(\\w+)/login"', html) == ["patient", "doctor", "reception", "admin"]
        proof = re.search('name="__RequestVerificationToken"[^>]*value="([^"]+)"', html)[1]
        data = urllib.parse.urlencode(dict(credentials, __RequestVerificationToken=proof)).encode()
        target = self.opener.open(f"{HOST}/auth/login/{page}", data).url
        assert target == f"{HOST}/{page}/dashboard"
        assert self.call("auth/me")["role"] == role
        self.headers["X-CSRF-TOKEN"] = self.call("auth/csrf")["requestToken"]
        return self


def seeded():
    source = (ROOT / "src/Hms.Api/Services/DbSeeder.cs").read_text()
    rows = re.findall(r'new\(Roles\.(\w+), "[^"]+", "([^"]+)", "[0-9]+", "([^"]+)"', source)
    return {role: dict(email=email, password=pw) for role, email, pw in rows}


def account(label):
    return dict(email=label + secrets.token_hex(6) + "@example.invalid", password=secrets.token_urlsafe(20))


def phone():
    return "9" + str(secrets.randbelow(10**9)).zfill(9)


def pair(fn):
    with ThreadPoolExecutor(2) as pool:
        return list(pool.map(fn, (0, 1)))


def workflow():
    if (os.environ.get("Mongo__Database") != "sanjivani_01_test" or
            os.environ.get("Mongo__ConnectionString") != "mongodb://127.0.0.1:27964" or
            os.environ.get("ASPNETCORE_URLS") != HOST):
        raise SystemExit("Requires the isolated sanjivani-01 test environment on 5198.")
    public = Client().call
    assert public("health")["mongo"]
    public("auth/me", expect=401)
    demo = seeded()
    admin = Client().portal("Admin", demo["Admin"])
    a = admin.call
    desk = Client().portal("Receptionist", demo["Receptionist"])
    r = desk.call
    other = Client().portal("Doctor", demo["Doctor"]).call
    anti = admin.headers.pop("X-CSRF-TOKEN")
    a("users", "POST", {}, 400)
    admin.headers["X-CSRF-TOKEN"] = anti
    zone = ZoneInfo(a("config/clinic")["timeZone"])
    now = dt.datetime.now(zone)
    today = now.date()
    tomorrow = today + dt.timedelta(days=1)
    start = (now + dt.timedelta(minutes=45)).replace(second=0, microsecond=0)
    if (start + dt.timedelta(minutes=65)).date() != today:
        raise SystemExit("Today's clinic day needs at least 110 minutes remaining.")
    dept = next(x for x in a("departments?pageSize=50")["items"] if x["isActive"] and x["code"] != "EMR")
    credentials = account("doctor")
    doctor = a("doctors", "POST", dict(credentials, fullName="Workflow Doctor", departmentId=dept["id"],
               specialization="Demo", qualification="Demo", registrationNo=secrets.token_hex(6),
               consultationFee=500, slotMinutes=30), 201)
    doc = doctor["id"]
    d = Client().portal("Doctor", credentials).call
    path = f"doctors/{doc}"

    def session(offset, end, minutes=15, capacity=1):
        def wall(n):
            return (start + dt.timedelta(minutes=n)).strftime("%H:%M")
        return dict(start=wall(offset), end=wall(end), slotMinutes=minutes, maxPatients=capacity)

    def day(date, *sessions):
        return dict(dayOfWeek=(date.weekday()+1) % 7, isOff=False, sessions=sessions)

    schedule = path + "/schedule"
    a(schedule, "PUT", [day(today, session(0, 30), session(15, 60))], 400)
    a(schedule, "PUT", [day(today, session(0, 30))])
    a(schedule, "PUT", [day(tomorrow, session(0, 60, 10, 6))])
    slots = a(path + "/slots?date=" + str(today))
    assert len(slots) == 2 and all(x["status"] == "Available" for x in slots)
    before = a("dashboard/operations?date=" + str(today))
    tomorrow_slots = a(path + "/slots?date=" + str(tomorrow))
    assert len(tomorrow_slots) == 6

    def register(label):
        login = account(label)
        body = dict(login, fullName="Workflow " + label, gender="Other", phone=phone(),
                    dateOfBirth="1999-01-01", role="Admin")
        auth = public("auth/register", "POST", body)
        assert auth["user"]["role"] == "Patient"
        client = Client(auth["token"])
        return login, client, client.call("patients/me")

    people = [register("one"), register("two")]
    for _, client, profile in people:
        contact = dict(phone=profile["phone"], address="Demo")
        assert client.call("patients/me", "PATCH", contact)["uhid"] == profile["uhid"]
    public("auth/register", "POST", dict(account("duplicate"), fullName="Duplicate", gender="Other",
           phone=people[0][2]["phone"], dateOfBirth="1999-01-01"), 409)
    print("PASS portal cookie, CSRF, patient registration, duplicate check and schedule")

    def book(slot, **extra):
        return dict(doctorId=doc, startTime=slot["startTime"], reason="Synthetic visit", **extra)

    results = pair(lambda i: people[i][1].call("appointments", "POST", book(slots[i]), (201, 409)))
    winner, = [i for i in range(2) if results[i].get("id")]
    login, client, patient = people[winner]
    p = client.call
    q = people[1-winner][1].call
    visit = results[winner]
    visit_id = visit["id"]
    pid = patient["id"]
    v = "appointments/" + visit_id
    chart = "patients/" + pid
    assert visit["patientId"] == pid and visit["fee"] == 500
    for unauthorized in [p, r, d]:
        unauthorized("dashboard/clinics", expect=403)
    def clinic(day):
        result = a(f"dashboard/clinics?date={day}")
        assert "patientId" not in json.dumps(result)
        return next(row for row in result["clinics"] if row["doctorId"] == doc)
    assert clinic(tomorrow)["openings"] == 6
    assert all(x["status"] != "Available" for x in p(path + "/slots?date=" + str(today)))
    moves = v + "/reschedule-slots?date=" + str(today)
    assert sorted(x["status"] for x in p(moves)) == ["Available", "Booked"]
    q(moves, expect=403)
    assert all(x["status"] != "Available" for x in q(path + "/slots?date=" + str(today)))
    for search in [visit_id, patient["uhid"], patient["phone"]]:
        rows = r(f"appointments?date={today}&search=" + urllib.parse.quote(search))["items"]
        assert any(x["id"] == visit_id for x in rows)
    assert p(v + "/slip") == r(v + "/slip")
    q(v + "/slip", expect=403)
    q(chart, expect=403)
    other(chart, expect=403)
    assert not other("patients?search=" + patient["uhid"])["items"]
    assert d("patients?search=" + patient["uhid"])["items"][0]["id"] == pid
    p(v + "/reschedule", "PATCH", dict(startTime=slots[0]["startTime"][:11] + "00:01:00Z"), 409)
    assert p(v)["startTime"] == visit["startTime"]
    arrival = pair(lambda _: r(v + "/checkin", "POST"))
    assert arrival[0]["tokenNumber"] == arrival[1]["tokenNumber"] == visit["tokenNumber"]
    assert arrival[0]["checkedInAt"] == arrival[1]["checkedInAt"]
    assert clinic(today)["waiting"] == 1 and clinic(today)["openings"] == 0
    assert p("patients/me/visits")["items"][0]["peopleAhead"] == 0
    assert not q("patients/me/visits")["items"]
    assert [x["id"] for x in d("appointments/queue")] == [visit_id]
    assert d("appointments/schedule")[0]["id"] == visit_id
    r(v + "/status", "PATCH", dict(status="InConsultation"), 403)
    assert d("appointments/call-next", "POST")["id"] == visit_id
    assert d("appointments/call-next", "POST")["id"] == visit_id
    assert r(v)["status"] == "InConsultation"
    print("PASS two requests for final capacity, search, slip, reschedule rollback, check-in and queue")

    consult = v + "/consultation"
    assert d(consult)["version"] == 0
    other(consult, expect=403)
    r(consult, expect=403)
    p(consult, expect=403)
    body = dict(version=0, chiefComplaint="Demo", notes="INTERNAL-ONLY")
    assert d(consult, "PUT", body)["version"] == 1
    d(consult, "PUT", body, 409)
    d(consult + "/sign", "POST", {"version": 1}, 400)
    p(v + "/summary", expect=404)
    assert not p(chart + "/records")["items"]
    body.update(version=1, findings="Synthetic", diagnosis="Demo", advice="Demo",
                followUpDate=str(tomorrow), investigations=["Demo Test"],
                items=[dict(medicineName="Demo", dosage="Demo", frequency="Demo", durationDays=1)])
    assert d(consult, "PUT", body)["version"] == 2
    assert d(consult)["notes"] == body["notes"]
    r(consult + "/sign", "POST", {"version": 2}, 403)
    other(consult + "/sign", "POST", {"version": 2}, 403)
    signed = pair(lambda _: d(consult + "/sign", "POST", {"version": 2}))
    assert signed[0]["signedAt"] == signed[1]["signedAt"] and signed[0]["status"] == "Signed"
    d(consult, "PUT", dict(body, version=3), 409)
    assert not d("appointments/queue")
    assert r(v)["status"] == "Completed" and p(v)["hasSignedSummary"]
    assert "notes" not in p(v + "/summary") and body["notes"] not in json.dumps(r(v))
    assert len(p(chart + "/records")["items"]) == len(p(chart + "/prescriptions")["items"]) == 1
    assert body["notes"] not in json.dumps(p(chart + "/records"))
    d(consult + "/amendments", "POST", dict(version=3, text="Correction"))
    assert len(p(v + "/summary")["amendments"]) == 1
    for url in (v + "/summary", chart + "/records", chart + "/prescriptions", chart + "/reports"):
        q(url, expect=403)
        other(url, expect=403)
    assert not p(chart + "/reports")
    test, = d(chart + "/reports")
    assert test["status"] == "Pending"
    release = "reports/" + test["id"] + "/release"
    r(release, "PUT", dict(result="Demo"), 403)
    lab = account("lab")
    a("users", "POST", dict(lab, fullName="Workflow Lab", role="LabTechnician"))
    technician = Client(public("auth/login", "POST", lab)["token"]).call
    r("reports/pending", expect=403)
    p("reports/pending", expect=403)
    technician("patients", expect=403)
    order, = [x for x in technician("reports/pending?pageSize=50")["items"] if x["id"] == test["id"]]
    assert order["uhid"] == patient["uhid"] and "phone" not in order
    technician(release, "PUT", dict(result="Synthetic result"))
    assert not any(x["id"] == test["id"] for x in technician("reports/pending")["items"])
    technician(release, "PUT", dict(result="Replacement"), 409)
    assert p(chart + "/reports")[0]["status"] == "Released"
    print("PASS draft conflict, private notes, repeated signing, amendments, chart scoping and lab release")

    bill, = r("invoices?appointmentId=" + visit_id)["items"]
    invoice = "invoices/" + bill["id"]
    receipt = invoice + "/receipt"
    assert bill["totalAmount"] == 500 and bill["status"] == "Unpaid"
    assert a("dashboard/operations")["outstanding"] - before["outstanding"] == 500
    r(invoice + "/pay", "PATCH", dict(paymentMethod="Invalid"), 400)
    p(receipt, expect=409)
    p(invoice + "/pay", "PATCH", dict(paymentMethod="Cash"), 403)
    paid = pair(lambda _: r(invoice + "/pay", "PATCH", dict(paymentMethod="Cash")))
    desk.lose_response(invoice + "/pay", "PATCH", dict(paymentMethod="Cash"))
    assert r(invoice + "/pay", "PATCH", dict(paymentMethod="Cash"))["paidAt"] == paid[0]["paidAt"]
    assert paid[0]["paidAt"] == paid[1]["paidAt"]
    r(invoice + "/pay", "PATCH", dict(paymentMethod="Card"), 409)
    assert r(v + "/payment", "PATCH", dict(paymentMode="Cash"))["paymentStatus"] == "Paid"
    assert len(p("invoices?status=Paid&appointmentId=" + visit_id)["items"]) == 1
    assert not p("invoices?status=Unpaid")["items"]
    printed = p(receipt)
    assert printed == r(receipt) and b"500.00" in printed
    q(receipt, expect=403)
    d(receipt, expect=403)
    public(receipt, expect=401)
    p("dashboard/operations", expect=403)
    after = Client().portal("Admin", demo["Admin"]).call("dashboard/operations")
    assert after["collected"] - before["collected"] == 500
    assert after["outstanding"] == before["outstanding"]
    assert after["completed"] == before["completed"] + 1
    assert after["paidInvoiceIds"].count(bill["id"]) == 1
    assert a(f"invoices?appointmentId={visit_id}&paidDate={today}")["total"] == 1
    assert a(f"invoices?appointmentId={visit_id}&paidDate={tomorrow}")["total"] == 0
    assert Client().portal("Patient", login).call(receipt) == printed
    print("PASS one INR 500 bill, failed payment, repeated payment, same receipt, zero balance, fresh login")

    future = p("appointments", "POST", book(tomorrow_slots[0], followUpOfId=visit_id), 201)
    assert future["followUpOfId"] == visit_id and future["fee"] == 250
    f = "appointments/" + future["id"]
    client.lose_response(f + "/reschedule", "PATCH", dict(startTime=tomorrow_slots[1]["startTime"]))
    p(f + "/reschedule", "PATCH", dict(startTime=tomorrow_slots[1]["startTime"]))
    assert p(f)["startTime"] == tomorrow_slots[1]["startTime"]
    assert p("appointments?date=" + str(tomorrow))["total"] == 1
    prepaid = r(f + "/payment", "PATCH", dict(paymentMode="UPI"))
    assert prepaid["paymentStatus"] == "Paid"
    assert a("dashboard/operations")["collected"] == after["collected"] + 250
    p(f + "?reason=Demo", "DELETE", expect=204)
    assert p(f)["paymentStatus"] == "Refunded"
    assert a("dashboard/operations")["collected"] == after["collected"]
    assert p("invoices?appointmentId=" + future["id"])["items"][0]["status"] == "Cancelled"
    r(f + "/checkin", "POST", expect=409)
    assert p(f)["status"] == "Cancelled" and p(f)["cancelledReason"] == "Demo"
    later = p("appointments", "POST", book(tomorrow_slots[1]), 201)
    a(schedule, "PUT", [day(tomorrow, session(0, 60, 10, 4))])
    assert p("appointments/" + later["id"])["needsReschedule"]
    assert clinic(tomorrow)["review"] == 1
    p("appointments/" + later["id"] + "/reschedule", "PATCH", dict(startTime=tomorrow_slots[2]["startTime"]))
    assert not p("appointments/" + later["id"])["needsReschedule"]
    a(path + "/leave", "POST", dict(startDate=str(tomorrow), endDate=str(tomorrow), reason="Demo"))
    flagged = a("appointments?needsReschedule=true&doctorId=" + doc)["items"]
    assert any(x["id"] == later["id"] for x in flagged)
    q("appointments", "POST", book(tomorrow_slots[3]), 409)
    a(schedule, "PUT", [day(today, session(0, 30), session(30, 60))])
    walk_body = dict(fullName="Demo Walkin", dateOfBirth="1990-01-01", gender="Other", phone=phone())
    walk = r("patients", "POST", walk_body, 201)
    assert r("patients/lookup?phone=" + walk_body["phone"])["id"] == walk["id"]
    r("patients", "POST", walk_body, 409)
    issue = "patients/" + walk["id"] + "/registration-code"
    p(issue, "POST", dict(identityVerified=True), 403)
    r(issue, "POST", dict(identityVerified=False), 400)
    code = r(issue, "POST", dict(identityVerified=True))["code"]
    link = dict(walk_body, **account("walk"), registrationCode=code)
    public("auth/register", "POST", dict(link, phone=phone()), 409)
    linked = Client(public("auth/register", "POST", link)["token"]).call
    assert linked("patients/me")["uhid"] == walk["uhid"]
    public("auth/register", "POST", dict(link, **account("reuse")), 409)
    r(issue, "POST", dict(identityVerified=True), 409)
    appointment = dict(doctorId=doc, patientId=walk["id"], reason="Synthetic")
    arrival = r("appointments/walk-in", "POST", appointment, 201)
    r("appointments/walk-in", "POST", appointment, 409)
    assert arrival["status"] == "CheckedIn" and arrival["tokenNumber"] != visit["tokenNumber"]
    missing = r("appointments/" + arrival["id"] + "/status", "PATCH", dict(status="NoShow", cancelledReason="Demo"))
    assert missing["status"] == "NoShow" and missing["cancelledReason"] == "Demo"
    print("PASS linked follow-up, lost reschedule response, cancellation, leave, verified walk-in link and no-show")

    staff = "users/" + doctor["userId"] + "/active"
    a(staff, "PATCH", dict(isActive=False))
    d("auth/me", expect=401)
    public("auth/login", "POST", credentials, 401)
    assert not a(path)["isActive"]
    a(staff, "PATCH", dict(isActive=True))
    d("auth/me", expect=401)
    assert Client().portal("Doctor", credentials).call(consult)["status"] == "Signed"
    p("auth/logout", "POST", expect=204)
    p("auth/me", expect=401)
    r("auth/logout", "POST", expect=204)
    r("auth/me", expect=401)
    audit = a("audit?pageSize=50")["items"]
    assert any(x["action"] == "Consultations.Sign" and x["reference"] == visit_id for x in audit)
    assert not any(x in json.dumps(audit) for x in ("INTERNAL-ONLY", login["password"], "Synthetic result"))
    print("PASS account deactivation, session revocation, protected audit")


if __name__ == "__main__":
    workflow()
