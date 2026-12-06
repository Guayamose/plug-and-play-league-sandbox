"""Tiny protocol stand-in for OS-process ownership tests; never a game runtime."""
import hashlib
import json
import pathlib
import sys
import time

options = dict(zip(sys.argv[1::2], sys.argv[2::2]))
config = json.loads(pathlib.Path(options["--config"]).read_text())
catalog_bytes = pathlib.Path(options["--item-catalog"]).read_bytes()
catalog = json.loads(catalog_bytes)
behavior = config.get("behavior")
roster = [dict(clientId=n, playerId=n + 1, team=100 if n < 5 else 200,
               champion=name, netId=100 + n) for n, name in enumerate(config["champions"])]
status = dict(isInitialized=True, started=False, terminated=False, truncated=False,
              invalid=False, gameTimeMs=0, winner=None)
metadata = dict(runtimeIdentityVerified=behavior != "reject-ready", membershipEnforced=True,
                constraintsEnforced=True, constraintEnforcementOwner="engine_shop",
                inventoryConstraintContract="map11-shop-4.20-v1", itemIds=catalog["itemIds"],
                sha256=hashlib.sha256(catalog_bytes).hexdigest(), **catalog["validation"])


def emit(value):
    print(json.dumps(value), flush=True)


emit(dict(type="ready", protocol=1, mode="diagnostic", contentValidated=False,
          itemCatalog=metadata, roster=roster, status=status,
          fixedStepMs=50, episodeMaxMs=float(options["--episode-max-ms"])))
for line in sys.stdin:
    request = json.loads(line)
    op = request["op"]
    if op == "close":
        if behavior == "hang-close":
            time.sleep(3600)
        emit(dict(id=request["id"], type="closed", status=status))
        break
    if op == "step" and behavior == "hang-step":
        time.sleep(3600)
    response_type = {"init": "initialized", "start": "started", "step": "stepped", "observe": "observation"}[op]
    if op == "start":
        status["started"] = True
    if op == "step":
        if request["actions"] and request["actions"][0].get("type") == "reject":
            emit(dict(id=request["id"], type="error", code="invalid_request", status=status))
            continue
        status["gameTimeMs"] = min(float(options["--episode-max-ms"]), status["gameTimeMs"] + request["ticks"] * 50)
        status["truncated"] = status["gameTimeMs"] == float(options["--episode-max-ms"])
    views = [dict(clientId=n, self=dict(clientId=n), gameTimeMs=status["gameTimeMs"])
             for n in request["clientIds"]]
    emit(dict(id=request["id"], type=response_type, status=status, observations=views))
