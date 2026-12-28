"""Run only against the isolated local development instance used by visit.py."""
import datetime as dt
import os
import secrets
import subprocess
from zoneinfo import ZoneInfo
from visit import Client, HOST, account, pair, phone, seeded

mongo = "mongodb://127.0.0.1:27964"
database = "sanjivani_01_test"


def test_offers():
    if (os.environ.get("Mongo__Database") != database or os.environ.get("Mongo__ConnectionString") != mongo
            or os.environ.get("ASPNETCORE_URLS") != HOST):
        raise SystemExit("Requires the isolated sanjivani-01 environment.")
    public = Client().call
    a = Client().portal("Admin", seeded()["Admin"]).call
    r = Client().portal("Receptionist", seeded()["Receptionist"]).call
    now = dt.datetime.now(ZoneInfo(a("config/clinic")["timeZone"]))
    today = now.date()
    day = today + dt.timedelta(days=2)
    dept = next(x for x in a("departments?pageSize=50")["items"] if x["isActive"] and x["code"] != "EMR")
    credentials = account("offers")
    doctor = a("doctors", "POST", dict(credentials, fullName="Synthetic clinic", departmentId=dept["id"],
               specialization="Demo", qualification="Demo", registrationNo=secrets.token_hex(6),
               consultationFee=500, slotMinutes=15, room="Test room"), 201)
    doc = doctor["id"]
    path = "doctors/" + doc
    schedule = [dict(dayOfWeek=(day.weekday()+1) % 7, isOff=False,
                     sessions=[dict(start="10:00", end="12:00", slotMinutes=15, maxPatients=8)])]
    a(path + "/schedule", "PUT", schedule)
    times = [x["startTime"] for x in a(path + "/slots?date=" + str(day)) if x["status"] == "Available"]
    assert len(times) == 8
    def register():
        user = dict(account("earlier"), fullName="Synthetic user", gender="Other", phone=phone(), dateOfBirth="1999-01-01")
        return Client(public("auth/register", "POST", user)["token"]).call
    patients = [register(), register(), register()]
    assert patients[0]("patients/me/visits")["items"] == []
    def book(i, slot):
        return patients[i]("appointments", "POST", dict(doctorId=doc, startTime=times[slot], reason="Demo"), 201)["id"]
    refs = [book(0, 7), book(1, 6)]
    paths = ["appointments/" + ref + "/earlier" for ref in refs]
    def panel(i):
        data = patients[i]("patients/me/visits")
        item, = data["items"]
        assert item["id"] == refs[i] and item["room"] == "Test room" and "patientId" not in item
        return item
    def release(slot):
        uid = book(2, slot)
        patients[2]("appointments/" + uid, "DELETE", expect=204)
        return uid
    def watch(i, enabled=True):
        patients[i](paths[i], "PUT", dict(enabled=enabled), 204)
    def accept(i, key, status):
        return patients[i](paths[i] + "/accept", "POST", dict(key=key), status)
    public("patients/me/visits", expect=401)
    for staff in [a, r]:
        staff("patients/me/visits", expect=403)
        staff(paths[0], "PUT", dict(enabled=True), 403)
    patients[1](paths[0], "PUT", dict(enabled=True), 403)
    watch(0)
    watch(0)
    declined = release(0)
    first = panel(0)["offer"]
    assert first["startTime"] == times[0] and panel(1)["offer"] is None
    patients[1](paths[0] + "/accept", "POST", dict(key=first["key"]), 403)
    watch(0, False)
    watch(0, False)
    accept(0, first["key"], 409)
    assert panel(0)["startTime"] == times[7] and not panel(0)["watching"]
    print("PASS ownership, opt-in only, rejection, retries and unchanged original")
    watch(0)
    expired = release(1)
    expiring = panel(0)["offer"]
    # Age only these dedicated synthetic timestamps, without changing the host clock.
    script = f"""
        if (db.getName() !== '{database}') throw Error();
        const visits = db.appointments;
        const age = (id, field, minutes) => {{
            const match = {{_id:ObjectId(id),DoctorId:'{doc}'}};
            const result = visits.updateOne(match,{{$set:{{[field]:new Date(Date.now()-minutes*60000)}}}});
            if (result.modifiedCount !== 1) throw Error();
        }};
        age('{declined}','ReleasedSlotAt',18);
        age('{expired}','ReleasedSlotAt',16);
        age('{refs[0]}','EarlierRequestedAt',17);
    """
    subprocess.run(["mongosh", mongo + "/" + database, "--quiet", "--eval", script], check=True)
    assert panel(0)["offer"] is None
    accept(0, expiring["key"], 409)
    watch(1)
    release(2)
    offer = panel(0)["offer"]
    assert offer["startTime"] == times[2] and offer["key"] == panel(1)["offer"]["key"]
    result = pair(lambda i: accept(i, offer["key"], (200, 409)))
    winner, = [i for i in range(2) if result[i].get("id")]
    loser = 1 - winner
    assert accept(winner, offer["key"], 200)["startTime"] == times[2]
    assert panel(winner)["startTime"] == times[2] and panel(loser)["startTime"] == times[7-loser]
    assert panel(loser)["offer"] is None
    accept(loser, offer["key"], 409)
    print("PASS expired offer, simultaneous acceptance, unique winner and retry safety")
    release(3)
    changed = panel(loser)["offer"]
    a(path + "/leave", "POST", dict(startDate=str(day), endDate=str(day), reason="Demo"))
    assert panel(loser)["needsReschedule"] and not panel(loser)["offer"]
    accept(loser, changed["key"], 409)
    assert panel(loser)["startTime"] == times[7-loser]
    print("PASS leave invalidation and original retained")

    start = now + dt.timedelta(minutes=40)
    end = start + dt.timedelta(minutes=45)
    if end.date() != today:
        raise SystemExit("Queue check needs at least 85 minutes left today.")
    a(path + "/schedule", "PUT", [dict(dayOfWeek=(today.weekday()+1) % 7, isOff=False,
        sessions=[dict(start=start.strftime("%H:%M"), end=end.strftime("%H:%M"), slotMinutes=15, maxPatients=3)])])
    d = Client().portal("Doctor", credentials).call
    active = [r("appointments/walk-in", "POST", dict(doctorId=doc, patientId=p("patients/me")["id"], reason="Demo"), 201)
              for p in patients]
    def current(i):
        result = patients[i]("patients/me/visits")
        for j in range(3):
            if i != j:
                assert active[j]["id"] not in str(result) and active[j]["patientId"] not in str(result)
        return next(x for x in result["items"] if x["id"] == active[i]["id"])
    assert [current(i)["peopleAhead"] for i in range(3)] == [0, 1, 2]
    d("appointments/" + active[2]["id"] + "/status", "PATCH", dict(status="InConsultation"))
    assert current(2)["status"] == "InConsultation"
    assert [current(i)["peopleAhead"] for i in range(2)] == [1, 2]
    r("appointments/" + active[0]["id"] + "/status", "PATCH", dict(status="NoShow"))
    assert current(0)["status"] == "NoShow" and current(1)["peopleAhead"] == 1
    print("PASS empty state, service order, private counts, priority change and no-show")


if __name__ == "__main__":
    test_offers()
