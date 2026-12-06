"""Repository-relative paths for server project consumers."""

from xml.etree import ElementTree

GAME_ROOM_DIR = "Server/Apps/GameRoom"
META_DIR = "Server/Apps/Meta"
FEATURES_DIR = "Server/Features"
CORE_DIR = "Server/Core"

GAME_ROOM_PROJECT = f"{GAME_ROOM_DIR}/GameRoom.csproj"
META_PROJECT = f"{META_DIR}/Meta.csproj"
FEATURES_PROJECT = f"{FEATURES_DIR}/Features.csproj"
CORE_PROJECT = f"{CORE_DIR}/Core.csproj"
META_SOURCE_DIRS = (META_DIR, FEATURES_DIR, CORE_DIR)
SHARED_PACKAGE_PROJECTS = (
    ('LiteGame.Net', 'Packages/com.litegame.shared/Runtime/Net/LiteNet.csproj'),
    ('LiteGame.Math', 'Packages/com.litegame.shared/Runtime/Math/LiteMath.csproj'),
    ('LiteGame.Sim', 'Packages/com.litegame.shared/Runtime/Sim/LiteSim.csproj'),
    ('LiteGame.Protocol', 'Packages/com.litegame.shared/Runtime/Protocol/LiteProtocol.csproj'),
    ('LiteGame.Codec', 'Packages/com.litegame.shared/Runtime/Codec/LiteCodec.csproj'),
    ('LiteGame.Sync', 'Packages/com.litegame.shared/Runtime/Sync/LiteSync.csproj'),
)
RETIRED_ROOM_PACKAGES = frozenset({'litegame.room.kernel', 'litegame.room.hosting'})
WINDOWS_ROOM_APPHOST = "RoomServer.exe"


def assembly_name(project):
    name = ElementTree.parse(project).findtext("./PropertyGroup/AssemblyName")
    if not name:
        raise ValueError(f"Missing AssemblyName in {project}")
    return name
