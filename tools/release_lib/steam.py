"""Windows Steamworks adapter for the existing GZR_KZB Workshop item only."""
from contextlib import contextmanager
import ctypes as c
import os
import time

from .common import APP, ITEM, LIB, Stop, game, local_dir, require, save_once

P, U, H, B, S = c.c_void_p, c.c_uint32, c.c_uint64, c.c_bool, c.c_char_p


class Query(c.Structure):
    _fields_ = [('handle', H), ('status', U), ('count', U), ('total', U), ('cache', B), ('cursor', c.c_char * 256)]


class Details(c.Structure):
    _fields_ = [('id', H), ('status', U), ('type', U), ('creator', U), ('app', U), ('title', c.c_char * 129),
                ('desc', c.c_char * 8000), ('owner', H), ('created', U), ('updated', U), ('added', U),
                ('visibility', U), ('banned', B), ('accepted', B), ('truncated', B), ('tags', c.c_char * 1025),
                ('file', H), ('preview', H), ('filename', c.c_char * 260), ('size', U), ('previewSize', U),
                ('url', c.c_char * 256), ('up', U), ('down', U), ('score', c.c_float), ('children', U), ('totalBytes', H)]


class Submitted(c.Structure):
    _fields_ = [('status', U), ('agreement', B), ('id', H)]


def validate_item(d, owner, deps):
    require(d.status == 1 and d.app == APP and d.id == ITEM and d.title.decode() == '蛊真人扩展包',
            'Steam 游戏或原物品不匹配，已停止。')
    require(owner and d.owner == owner, '当前登录用户并非物品作者。')
    require(d.visibility == 0 and not d.banned and not d.truncated, '物品不可公开更新或简介被截断。')
    require(deps == [LIB], '原物品的必需物品不是单独的 RitsuLib；不会自动更改依赖。')
    return {'id': d.id, 'updated': d.updated, 'bytes': d.size, 'preview': d.preview, 'file': d.file,
            'deps': deps, 'description': d.desc.decode().replace('\r\n', '\n').strip()}


class Steam:
    def __init__(self, api):
        self.api = api

    def fn(self, name, result, *args):
        func = getattr(self.api, 'SteamAPI_' + name)
        func.restype, func.argtypes = result, args
        return func

    def connect(self):
        self.ugc = self.fn('SteamUGC_v020', P)()
        self.utils = self.fn('SteamUtils_v010', P)()
        self.user = self.fn('SteamUser_v023', P)()
        require(self.ugc and self.utils and self.user and self.fn('ISteamUtils_GetAppID', U, P)(self.utils) == APP,
                'Steam 接口或 AppID 不匹配。')

    def wait(self, call, callback, struct, timeout):
        require(call, 'Steam 未返回有效调用号。')
        pump = self.fn('RunCallbacks', None)
        done = self.fn('ISteamUtils_IsAPICallCompleted', B, P, H, P)
        result = self.fn('ISteamUtils_GetAPICallResult', B, P, H, P, c.c_int, c.c_int, P)
        failed, out = B(), struct()
        deadline = time.monotonic() + timeout
        while not done(self.utils, call, c.byref(failed)):
            require(time.monotonic() < deadline, 'Steam 响应超时，请检查客户端与网络。')
            pump()
            time.sleep(0.25)
        require(not failed.value and result(self.utils, call, c.byref(out), c.sizeof(out), callback, c.byref(failed))
                and not failed.value, 'Steam 无法取得回执，请核对客户端连接。')
        return out

    def inspect(self):
        q = self.fn('ISteamUGC_CreateQueryUGCDetailsRequest', H, P, P, U)(self.ugc, c.byref(H(ITEM)), 1)
        require(q not in (0, 2**64 - 1), '无法创建工坊查询。')
        try:
            for option in ('ReturnChildren', 'ReturnLongDescription'):
                require(self.fn('ISteamUGC_Set' + option, B, P, H, B)(self.ugc, q, True), '查询选项无效。')
            call = self.fn('ISteamUGC_SendQueryUGCRequest', H, P, H)(self.ugc, q)
            r = self.wait(call, 3401, Query, 25)
            require(r.status == 1 and r.count == 1 and r.handle == q and not r.cache,
                    f'Steam 未返回唯一实时物品信息，状态 {r.status}。')
            d = Details()
            require(self.fn('ISteamUGC_GetQueryUGCResult', B, P, H, U, P)(self.ugc, q, 0, c.byref(d)), '读取物品失败。')
            dep = H()
            require(d.children == 1 and self.fn('ISteamUGC_GetQueryUGCChildren', B, P, H, U, P, U)(
                self.ugc, q, 0, c.byref(dep), 1), '工坊依赖异常。')
            return validate_item(d, self.fn('ISteamUser_GetSteamID', H, P)(self.user), [dep.value])
        finally:
            self.fn('ISteamUGC_ReleaseQueryUGCRequest', B, P, H)(self.ugc, q)

    def submit(self, stage, description, note, mark_attempt):
        handle = self.fn('ISteamUGC_StartItemUpdate', H, P, U, H)(self.ugc, APP, ITEM)
        require(handle not in (0, 2**64 - 1), 'Steam 不允许开始更新原物品。')
        for field, value in [('Content', str(stage)), ('Description', description)]:
            require(self.fn('ISteamUGC_SetItem' + field, B, P, H, S)(self.ugc, handle, value.encode()),
                    f'Steam 拒绝设置 {field}，尚未提交。')
        submit = self.fn('ISteamUGC_SubmitItemUpdate', H, P, H, S)
        mark_attempt()  # Durable, exclusive barrier immediately before the only mutating call.
        r = self.wait(submit(self.ugc, handle, note.encode()), 3404, Submitted, 600)
        require(r.status == 1 and r.id == ITEM and not r.agreement,
                f'Steam 结果 {r.status}，需确认协议：{bool(r.agreement)}。请人工核对，勿重传。')


@contextmanager
def client():
    require(os.name == 'nt' and c.sizeof(P) == 8, '工坊更新需要 Windows 64 位 Python。')
    dll = game() / 'data_sts2_windows_x86_64/steam_api64.dll'
    work = local_dir('client')
    save_once(work / 'steam_appid.txt', f'{APP}\n')
    previous, old = os.getcwd(), os.environ.get('SteamAppId')
    try:
        os.chdir(work)
        os.environ['SteamAppId'] = str(APP)
        sdk = Steam(c.CDLL(str(dll)))
        error = c.create_string_buffer(1024)
        if sdk.fn('InitFlat', c.c_int, P)(error):
            raise Stop('Steam 初始化失败：' + error.value.decode(errors='replace') +
                       ' 请确认 Steam 已登录且与工具在同一 Windows 会话；已自动使用专用 AppID 目录。')
        try:
            sdk.connect()
            yield sdk
        finally:
            sdk.fn('Shutdown', None)()
    finally:
        os.chdir(previous)
        if old is None:
            os.environ.pop('SteamAppId', None)
        else:
            os.environ['SteamAppId'] = old
