#!/usr/bin/env bash
# Smoke-test the published job without touching any running CADR services or volumes.
set -euo pipefail
cd "$(dirname "$0")/../.."
network="cadr-setup-test-$$"
image="$network:local"
pg=""
az=""
cleanup() {
  if [[ -n "$az" ]]; then docker rm -fv "$az" >/dev/null; fi
  if [[ -n "$pg" ]]; then docker rm -fv "$pg" >/dev/null; fi
  docker network rm "$network" >/dev/null
  docker image rm "$image" >/dev/null 2>&1 || true
}
docker network create "$network" >/dev/null
trap cleanup EXIT

docker build -q -t "$image" -f tools/docker/local-setup.Dockerfile .
pg=$(docker run -d --network "$network" --network-alias cadr.postgres \
  -e POSTGRES_DB=cadr -e POSTGRES_PASSWORD=postgres postgres:17-alpine)
start_storage() {
  az=$(docker run -d --network "$network" --network-alias cadr.azurite \
    mcr.microsoft.com/azure-storage/azurite azurite --blobHost 0.0.0.0 --skipApiVersionCheck --disableProductStyleUrl)
  docker exec "$az" timeout 30 sh -c 'until nc -z 127.0.0.1 10000; do sleep 1; done'
}
setup() {
  docker run --rm --network "$network" -e DOTNET_ENVIRONMENT=Docker "$image"
}
sql() { docker exec "$pg" psql -U postgres -d cadr -Atv ON_ERROR_STOP=1 -c "$1"; }
check_counts() {
  local result expected='24|24|24|23|22|21|21|2'
  result=$(sql 'SELECT (SELECT count(*) FROM "Users"."Users"), (SELECT count(*) FROM "Community"."UserProfiles"),
    (SELECT count(*) FROM "Shop"."Wallets"), (SELECT count(*) FROM "Projects"."AssetsFiles"),
    (SELECT count(*) FROM "Shop"."GameVersions"), (SELECT count(*) FROM "Shop"."LibraryEntries"),
    (SELECT count(*) FROM "Shop"."Orders"), (SELECT count(*) FROM "Community"."ChatMessages")')
  [[ "$result" == "$expected" ]] || { echo "Expected $expected, got $result" >&2; exit 1; }
  [[ $(sql 'SELECT count(*) FROM "Projects"."Projects"') == 23 ]]
}
start_storage
docker exec "$pg" timeout 30 sh -c 'until pg_isready -h 127.0.0.1 -U postgres; do sleep 1; done'
setup
check_counts
sql 'UPDATE "Projects"."Projects" SET "Name" = $$Edited$$ WHERE "Name" = $$Skyline$$'
setup
check_counts
[[ $(sql 'SELECT count(*) FROM "Projects"."Projects" WHERE "Name" = $$Edited$$') == 1 ]]

# Simulate losing only the storage volume. The existing database must not suppress uploads.
docker rm -fv "$az" >/dev/null
az=""
start_storage
setup
check_counts
docker exec "$az" node -e 'fetch("http://127.0.0.1:10000/devstoreaccount1/community-avatars/00000000-0000-0000-0000-000000000001.webp").then(async r => process.stdout.write(Buffer.from(await r.arrayBuffer())))' | cmp - src/LocalSetup/Data/Blobs/Avatars/alice.webp
for container in project-assets-files games-snapshots; do
  [[ $(docker logs "$az" 2>&1 | grep -c "PUT /devstoreaccount1/$container/.* 201 ") == 23 ]]
done
echo 'Local setup smoke test passed.'
