// Tests the all-or-nothing patch rules and the build id reader. Needs no game files.
#include "../loader/patch_core.h"
#include <stdio.h>
#include <string.h>
#define CHECK(x) do { if (!(x)) { printf("FAILED line %d: %s\n", __LINE__, #x); return 1; } } while (0)
static int writes, fail_at = -1;
static bool W(void*, uint8_t* at, const uint8_t* b, uint32_t n) { if (writes++ == fail_at) return false; memcpy(at, b, n); return true; }
int main() {
    static PatchLedger g; uint8_t m[64], before[64]; uint32_t at;
    for (int i = 0; i < 64; ++i) m[i] = before[i] = (uint8_t)i;
    ModLoaderPatch ok[2] = { { 8, 2, { 8, 9 }, { 1, 2 } }, { 20, 1, { 20 }, { 99 } } };
    ModLoaderPatch bad[2] = { { 30, 1, { 30 }, { 1 } }, { 40, 1, { 0 }, { 1 } } };
    CHECK(ApplyPatches(&g, m, 4, 60, bad, 2, W, 0, &at) == PATCH_MISMATCH && at == 40 && !memcmp(m, before, 64));
    fail_at = 1;
    CHECK(ApplyPatches(&g, m, 4, 60, ok, 2, W, 0, &at) == PATCH_WRITE_FAILED && !memcmp(m, before, 64) && !g.count);
    fail_at = -1;
    CHECK(ApplyPatches(&g, m, 4, 60, ok, 2, W, 0, &at) == PATCH_OK && m[8] == 1 && m[9] == 2 && m[20] == 99);
    ModLoaderPatch clash = { 9, 2, { 2, 10 }, { 0 } };
    CHECK(ApplyPatches(&g, m, 4, 60, &clash, 1, W, 0, &at) == PATCH_CONFLICT);
    ModLoaderPatch self[2] = { { 30, 2, { 30, 31 }, { 0 } }, { 31, 1, { 31 }, { 0 } } };
    CHECK(ApplyPatches(&g, m, 4, 60, self, 2, W, 0, &at) == PATCH_CONFLICT);
    ModLoaderPatch out = { 59, 2, { 59, 60 }, { 0 } }, zero = { 30, 0, { 0 }, { 0 } }, big = { 0xffffffff, 4, { 0 }, { 0 } };
    CHECK(ApplyPatches(&g, m, 4, 60, &out, 1, W, 0, &at) == PATCH_BAD_INPUT);
    CHECK(ApplyPatches(&g, m, 4, 60, &zero, 1, W, 0, &at) == PATCH_BAD_INPUT);
    CHECK(ApplyPatches(&g, m, 4, 60, &big, 1, W, 0, &at) == PATCH_BAD_INPUT);
    char id[13]; const char s[] = "x\0" "8bc760ee0dcf\0" "CAMERA\0" "8bc760ee0dcf\0" "0.2.0\0";
    CHECK(FindBuildId((const uint8_t*)s, sizeof s, id) && !strcmp(id, "8bc760ee0dcf"));
    CHECK(!FindBuildId((const uint8_t*)"\0" "8bc760ee0dcf\0" "CAMERA\0", 21, id) && !id[0]);
    // Taking over a call
    uint8_t* near = m + 40; ModLoaderPatch c;
    CHECK(CallPatch(10, 30, m, near, &c) && c.size == 5 && c.expect[0] == 0xe8 && c.expect[1] == 15 && !c.expect[4] && c.replace[1] == 25);
    CHECK(CallPatch(30, 10, m, near, &c) && c.expect[1] == (uint8_t)-25 && c.expect[4] == 0xff);
    CHECK(!CallPatch(10, 30, m, m + ((int64_t)3 << 30), &c));
    uint8_t stub[14]; WriteStub(stub, m); uint8_t* back; memcpy(&back, stub + 6, 8);
    CHECK(stub[0] == 0xff && stub[1] == 0x25 && !stub[2] && back == m);
    // What a start record says about the next start
    StartRecord r = { { 'B', 'H', 'S', '1' }, '0', START_LOADING, u"big-crew" };
    CHECK(PlanStart(r, sizeof r).turn_off && !PlanStart(r, sizeof r).without && !PlanStart(r, 100).turn_off && !PlanStart(r, 0).turn_off);
    r.mod[3] = '\\'; CHECK(!PlanStart(r, sizeof r).turn_off);
    r.mod[3] = '/'; CHECK(!PlanStart(r, sizeof r).turn_off);
    r.mod[0] = 0; CHECK(!PlanStart(r, sizeof r).turn_off);
    r.mod[0] = '.'; r.mod[1] = '.'; r.mod[2] = 0; CHECK(!PlanStart(r, sizeof r).turn_off);
    for (int i = 0; i < 262; ++i) r.mod[i] = 'a';
    CHECK(!PlanStart(r, sizeof r).turn_off);
    r.phase = START_WATCHING; CHECK(PlanStart(r, sizeof r).crashes == 1 && !PlanStart(r, sizeof r).without);
    r.crashes = '1'; CHECK(PlanStart(r, sizeof r).crashes == 2 && PlanStart(r, sizeof r).without);
    r.crashes = 'x'; CHECK(!PlanStart(r, sizeof r).without);
    r.crashes = '0'; r.phase = START_WITHOUT; CHECK(PlanStart(r, sizeof r).without);
    r.phase = START_GUEST; CHECK(PlanStart(r, sizeof r).guest_off && !PlanStart(r, sizeof r).turn_off && !PlanStart(r, sizeof r).without);
    r.phase = START_WITHOUT;
    r.mark[0] = 'X'; CHECK(!PlanStart(r, sizeof r).without);
    puts("core tests passed");
}
