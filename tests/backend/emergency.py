"""Focused emergency workflow checks. Same isolated test setup as visit.py."""
import os
import uuid

from visit import HOST, Client, account, pair, phone, seeded

PATH = "emergency-requests"


def key():
    return str(uuid.uuid4())


def synthetic():
    return dict(fullName="Synthetic Emergency", gender="Other", dateOfBirth="1999-01-01", phone=phone())


def verify():
    if (os.environ.get("Mongo__Database") != "sanjivani_01_test" or
            os.environ.get("Mongo__ConnectionString") != "mongodb://127.0.0.1:27964" or
            os.environ.get("ASPNETCORE_URLS") != HOST):
        raise SystemExit("Run only against the isolated sanjivani-01 test environment.")
    public = Client().call
    public(PATH, expect=401)
    demo = seeded()
    desks = [Client().portal("Receptionist", demo["Receptionist"]).call for _ in range(2)]
    desk = desks[0]
    doctor = Client().portal("Doctor", demo["Doctor"]).call
    doctor(PATH, expect=403)
    docs = desk("doctors?pageSize=100")["items"]
    emr = next(x["id"] for x in docs if x["departmentCode"] == "EMR" and x["isActive"])
    ordinary = next(x["id"] for x in docs if x["departmentCode"] != "EMR" and x["isActive"])

    def register():
        result = public("auth/register", "POST", dict(synthetic(), **account("emergency")))
        return Client(result["token"])

    patient, other = register(), register().call
    p = patient.call
    data = dict(requestKey=key(), callback=phone(), reason="Synthetic test")
    p(PATH, "POST", dict(data, callback="bad"), 400)
    p(PATH, "POST", dict(data, reason="a"*241), 400)
    p(PATH, "POST", dict(data, patientId=other("patients/me")["id"]), 403)
    p(PATH, "POST", dict(data, handedOff=True), 403)
    p(PATH + "/lookup", "POST", dict(search=data["callback"]), 403)
    first, second = pair(lambda _: p(PATH, "POST", data))
    assert first == second and first["status"] == "Submitted" and not first.get("arrival")
    assert len(p(PATH)) == 1 and other(PATH) == [] and p("appointments")["items"] == []
    p(PATH, "POST", dict(data, reason="changed"), 409)
    route = PATH + "/" + first["id"]
    for caller in [p, other, doctor]:
        caller(route, "POST", dict(action="Acknowledged"), 403)
    record = next(x for x in desk(PATH) if x["reference"] == first["reference"])
    assert not record["acknowledged"] and record["callback"] == data["callback"]
    assert record["patientName"] and record["reason"] == data["reason"]
    print("PASS scoped reads, role checks, validation, duplicate request and staff alert")

    def concurrently(path, **payload):
        results = pair(lambda i: desks[i](path, "POST", payload))
        assert results[0] == results[1]
        return results[0]

    ack = concurrently(route, action="Acknowledged")
    assert ack["status"] == "Acknowledged" and not ack.get("arrival")
    assert p(PATH)[0]["status"] == "Acknowledged"
    assert desk(route, "POST", dict(action="Contacted"))["contacted"]
    assert desk(route, "POST", dict(action="HandedOff"))["handedOff"]
    desk(route, "POST", dict(action="Arrived", doctorId=ordinary), 400)
    assert not p("appointments")["items"]
    result = concurrently(route, action="Arrived", doctorId=emr)
    visit = result["arrival"]
    assert visit["startTime"] and visit["status"] == "CheckedIn" and visit["tokenNumber"] > 0
    assert p(PATH)[0]["arrival"] == visit and p(PATH)[0]["handedOff"]
    assert len(p("appointments")["items"]) == 1 and other(PATH) == []
    other("appointments/" + visit["id"], expect=(403, 404))
    data["requestKey"] = key()
    patient.lose_response(PATH, "POST", data)
    again = p(PATH, "POST", data)
    assert len(p(PATH)) == 2 and again["id"] != first["id"]
    assert desk(PATH+"/"+again["id"], "POST", dict(action="Arrived", doctorId=emr))["arrival"] == visit
    assert len(p("appointments")["items"]) == 1
    print("PASS concurrent acknowledgement and arrival, one token, lost response, new request and visit reuse")

    walk = desk(PATH, "POST", dict(requestKey=key(), source="WalkIn", handedOff=True))
    assert walk["handedOff"] and not walk.get("patientName")
    path = PATH + "/" + walk["id"]
    desk(path, "POST", dict(action="Arrived", doctorId=emr), 400)
    info = synthetic()
    person = desk("patients", "POST", info, 201)
    matches = desk(PATH + "/lookup", "POST", dict(search=info["phone"]))
    assert matches[0]["id"] == person["id"]
    concurrently(path, action="Attach", patientId=person["id"])
    desk(path, "POST", dict(action="Attach", patientId=other("patients/me")["id"]), 409)
    arrival = concurrently(path, action="Arrived", doctorId=emr)["arrival"]
    assert arrival["id"] != visit["id"] and arrival["tokenNumber"] != visit["tokenNumber"]
    code = desk("patients/"+person["id"]+"/registration-code", "POST", dict(identityVerified=True))["code"]
    linked = Client(public("auth/register", "POST", dict(info, **account("walk"), registrationCode=code))["token"]).call
    assert linked(PATH)[0]["arrival"] == arrival
    call = desk(PATH, "POST", dict(requestKey=key(), source="Phone", patientId=person["id"], callback=phone()))
    assert linked(PATH)[0]["reference"] == call["reference"] and other(PATH) == []
    print("PASS walk-in before registration, safe patient linking, phone request and patient visibility")


if __name__ == "__main__":
    verify()
