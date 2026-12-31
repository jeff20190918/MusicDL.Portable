"""JSON-line bridge between the C# desktop UI and the upstream musicdl engine."""

from __future__ import annotations

import json
import os
import sys
import time
import traceback
import uuid
from concurrent.futures import FIRST_COMPLETED, CancelledError, ThreadPoolExecutor, as_completed, wait
from pathlib import Path
from threading import Condition, Lock, Thread, local

import requests
from rich.progress import Progress
from pathvalidate import sanitize_filepath

ROOT = Path(__file__).resolve().parent
sys.path.insert(0, str(ROOT / "vendor"))
BUNDLED_SITE_PACKAGES = ROOT / "python" / "Lib" / "site-packages"
for tool_directory in (BUNDLED_SITE_PACKAGES / "nodejs_wheel",):
    if tool_directory.is_dir():
        os.environ["PATH"] = str(tool_directory) + os.pathsep + os.environ.get("PATH", "")
try:
    from imageio_ffmpeg import get_ffmpeg_exe

    ffmpeg_path = Path(get_ffmpeg_exe())
    os.environ["PATH"] = str(ffmpeg_path.parent) + os.pathsep + os.environ.get("PATH", "")
    os.environ["IMAGEIO_FFMPEG_EXE"] = str(ffmpeg_path)
except Exception:
    pass

from musicdl import musicdl as musicdl_module
from musicdl.modules.sources import MusicClientBuilder


SOURCES = list(MusicClientBuilder.REGISTERED_MODULES.keys())
# These integrations retrieve or use DRM decryption keys in the upstream engine.
# Keep their names visible, but do not invoke those paths from this desktop app.
DISABLED_SOURCES = {
    "MOOVMusicClient": "上游下載流程需要未隨附的串流下載工具，本版停用。",
    "SoundCloudMusicClient": "此來源依賴 DRM 金鑰處理，本版停用。",
    "TIDALMusicClient": "此來源依賴受保護串流解密，本版停用。",
    "KKWSMusicClient": "需要 Quark Cookie；此版本未提供 Cookie 設定，暫時停用。",
    "FiveSongMusicClient": "需要 Quark Cookie；此版本未提供 Cookie 設定，暫時停用。",
    "HeishanMusicClient": "需要 Quark Cookie；此版本未提供 Cookie 設定，暫時停用。",
    "XiagebaMusicClient": "需要 Quark Cookie；此版本未提供 Cookie 設定，暫時停用。",
}
SEARCH_RECORDS_FOLDER = "搜尋記錄"
MUSIC_FOLDER = "音樂"
cached_songs = {}
active_download_control = None
download_control_lock = Lock()
SEARCH_TIMEOUT_SECONDS = 30
_search_request_scope = local()
_original_session_request = requests.Session.request


class DownloadControl:
    def __init__(self, song_ids, report):
        self.song_ids = set(song_ids)
        self.report = report
        self.condition = Condition()
        self.pause_all = False
        self.paused_ids = set()
        self.cancel_all = False
        self.cancelled_ids = set()
        self.states = {song_id: {"status": "waiting", "downloadedBytes": 0, "totalBytes": 0} for song_id in song_ids}

    def update(self, song_id, event):
        with self.condition:
            if song_id in self.states:
                if event.get("status") not in {"complete", "failed", "cancelled"} and (self.pause_all or song_id in self.paused_ids):
                    event["status"] = "paused"
                self.states[song_id] = {key: event.get(key, self.states[song_id].get(key, 0)) for key in ("status", "downloadedBytes", "totalBytes")}
        self.report(event)

    def command(self, command, song_ids):
        targets = set(song_ids) & self.song_ids if song_ids else self.song_ids
        with self.condition:
            if command == "pause":
                if song_ids:
                    self.paused_ids.update(targets)
                else:
                    self.pause_all = True
                state = "paused"
            elif command == "resume":
                if song_ids:
                    self.paused_ids.difference_update(targets)
                else:
                    self.pause_all = False
                    self.paused_ids.clear()
                state = "downloading"
            elif command == "cancel":
                if song_ids:
                    self.cancelled_ids.update(targets)
                else:
                    self.cancel_all = True
                self.condition.notify_all()
                return
            else:
                raise ValueError(f"不支援的下載控制：{command}")
            self.condition.notify_all()
        for song_id in targets:
            if self.states[song_id]["status"] not in {"complete", "failed", "cancelled"}:
                self.update(song_id, {"songId": song_id, **self.states[song_id], "status": state, "reason": ""})

    def checkpoint(self, song_id):
        with self.condition:
            while self.pause_all or song_id in self.paused_ids:
                if self.cancel_all or song_id in self.cancelled_ids:
                    raise CancelledError()
                self.condition.wait()
            if self.cancel_all or song_id in self.cancelled_ids:
                raise CancelledError()


def bounded_session_request(session, method, url, **kwargs):
    deadline = getattr(_search_request_scope, "deadline", None)
    if deadline is not None:
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise requests.Timeout(f"搜尋超過 {SEARCH_TIMEOUT_SECONDS} 秒，已略過逾時請求。")
        connect_timeout, read_timeout = min(5, remaining), min(8, remaining)
        timeout = kwargs.get("timeout")
        if isinstance(timeout, (tuple, list)) and len(timeout) == 2:
            kwargs["timeout"] = (min(float(timeout[0]), connect_timeout), min(float(timeout[1]), read_timeout))
        elif isinstance(timeout, (int, float)):
            kwargs["timeout"] = min(float(timeout), read_timeout)
        else:
            kwargs["timeout"] = (connect_timeout, read_timeout)
    return _original_session_request(session, method, url, **kwargs)


requests.Session.request = bounded_session_request


def flatten(items):
    flattened = []
    for item in items:
        episodes = item.episodes if isinstance(item.episodes, list) else []
        flattened.extend(episodes if episodes else [item])
    return flattened


def serialize_song(song):
    item_id = str(uuid.uuid4())
    cached_songs[item_id] = song
    return {
        "id": item_id,
        "title": song.song_name or "",
        "artists": song.singers or "",
        "album": song.album or "",
        "format": song.ext or "",
        "size": song.file_size or "",
        "duration": song.duration or "",
        "source": song.source or "",
        "rootSource": song.root_source or "",
        "quality": song.codec or (f"{song.bitrate} kbps" if song.bitrate else ""),
        "coverUrl": song.cover_url or "",
    }


def make_client(sources, output_dir, fast_search=False, search_limit=5):
    source_list = [name for name in sources if name in MusicClientBuilder.REGISTERED_MODULES]
    if not source_list:
        raise ValueError("請至少選擇一個有效音樂來源。")
    configs = {
        name: {
            "work_dir": output_dir,
            "search_size_per_source": search_limit,
            **({"max_retries": 1} if fast_search else {}),
        }
        for name in source_list
    }
    return musicdl_module.MusicClient(
        music_sources=source_list,
        init_music_clients_cfg=configs,
    )


def search_sources(client, keyword, progress_callback, music_dir, search_started_at=None):
    items = []
    timed_out_sources = set()
    progress_lock = Lock()
    max_workers = min(len(client.music_sources), 10)
    search_started_at = time.monotonic() if search_started_at is None else search_started_at
    search_deadline = time.monotonic() + SEARCH_TIMEOUT_SECONDS

    class SearchLog:
        """Observe errors that upstream catches and logs inside its search workers."""
        def __init__(self, logger):
            self.logger = logger
            self.errors = False
            self.timeout = False

        def __getattr__(self, name):
            return getattr(self.logger, name)

        def error(self, message, *args, **kwargs):
            text = str(message).lower()
            with progress_lock:
                self.errors = True
                self.timeout |= any(word in text for word in ("timeout", "timed out", "逾時"))
            return self.logger.error(message, *args, **kwargs)

    def search_one(source):
        started = time.monotonic()
        if progress_callback:
            progress_callback({"event": "search-source-status", "source": source, "status": "searching"})
        _search_request_scope.deadline = search_deadline
        music_client = client.music_clients[source]
        original_get, original_post = music_client.get, music_client.post
        original_logger = music_client.logger_handle
        search_log = SearchLog(original_logger)
        music_client.logger_handle = search_log

        def with_timeout(method):
            def request(*args, **kwargs):
                kwargs.setdefault("timeout", (5, 12))
                return method(*args, **kwargs)

            return request

        music_client.get = with_timeout(original_get)
        music_client.post = with_timeout(original_post)
        try:
            songs = music_client.search(
                keyword=keyword,
                num_threadings=client.clients_threadings[source],
                request_overrides=client.requests_overrides[source],
                rule=client.search_rules[source],
                main_process_context=progress,
                main_progress_id=progress_id,
                main_progress_lock=progress_lock,
            )
            status = "complete"
            if not songs:
                if search_log.timeout or time.monotonic() >= search_deadline:
                    status = "timeout"
                elif search_log.errors:
                    status = "failed"
            return songs, status, time.monotonic() - started
        except Exception as error:
            client.logger_handle.error(
                f"MusicClient.{source}.search >>> {keyword} (Error: {error})"
            )
            status = "timeout" if search_log.timeout or isinstance(error, (requests.Timeout, TimeoutError)) or time.monotonic() >= search_deadline else "failed"
            return [], status, time.monotonic() - started
        finally:
            music_client.get, music_client.post = original_get, original_post
            music_client.logger_handle = original_logger
            del _search_request_scope.deadline

    with Progress(disable=True) as progress:
        progress_id = progress.add_task("search", total=0)
        with ThreadPoolExecutor(max_workers=max_workers) as executor:
            futures = {executor.submit(search_one, source): source for source in client.music_sources}
            pending = set(futures)
            while pending:
                completed, pending = wait(pending, timeout=0.75, return_when=FIRST_COMPLETED)
                for future in completed:
                    source = futures[future]
                    songs, status, duration = future.result()
                    source_songs = flatten(songs)
                    for song in source_songs:
                        song.work_dir = music_dir
                    source_items = [serialize_song(song) for song in source_songs]
                    items.extend(source_items)
                    timed_out = status == "timeout"
                    if timed_out:
                        timed_out_sources.add(source)
                    if progress_callback:
                        progress_callback({
                            "event": "search-results",
                            "source": source,
                            "count": len(source_items),
                            "timedOut": timed_out,
                            "status": status,
                            "durationSeconds": round(duration, 2),
                            "items": source_items,
                        })

                if progress_callback:
                    page_task = next((task for task in progress.tasks if task.id == progress_id), None)
                    completed_pages = int(page_task.completed) if page_task else 0
                    total_pages = int(page_task.total or 0) if page_task else 0
                    elapsed = max(0, time.monotonic() - search_started_at)
                    remaining = (
                        elapsed * (total_pages - completed_pages) / completed_pages
                        if completed_pages > 0 and total_pages > completed_pages
                        else None
                    )
                    active_sources = [futures[future] for future in pending]
                    progress_callback({
                        "event": "search-progress",
                        "phase": "searching",
                        "completedPages": completed_pages,
                        "totalPages": total_pages,
                        "activeSources": active_sources,
                        "elapsedSeconds": round(elapsed),
                        "estimatedRemainingSeconds": round(remaining) if remaining is not None else None,
                    })
    return items, len(timed_out_sources)


def assign_unique_download_paths(song_infos, music_dir):
    os.makedirs(music_dir, exist_ok=True)
    reserved_paths = set()
    for song in song_infos:
        song.work_dir = music_dir
        song._save_path = None
        extension = song.ext.removeprefix(".")
        file_name = f"{song.song_name} - {song.identifier}.{extension}"
        base_path = Path(song.legalizepathlength(
            sanitize_filepath(str(Path(music_dir) / file_name))
        ))
        candidate = base_path
        index = 1
        while os.path.exists(candidate) or os.path.normcase(str(candidate)) in reserved_paths:
            candidate = Path(song.legalizepathlength(
                str(base_path.with_name(f"{base_path.stem} ({index}){base_path.suffix}"))
            ))
            index += 1
        song._save_path = str(candidate)
        reserved_paths.add(os.path.normcase(str(candidate)))


def move_download_records(music_dir, search_records_dir):
    source = Path(music_dir) / "download_results.pkl"
    if not source.is_file():
        return
    records_dir = Path(search_records_dir) / "下載結果"
    records_dir.mkdir(parents=True, exist_ok=True)
    stamp = time.strftime("%Y-%m-%d-%H-%M-%S")
    destination = records_dir / f"{stamp} download_results.pkl"
    index = 1
    while destination.exists():
        destination = records_dir / f"{stamp} download_results ({index}).pkl"
        index += 1
    source.replace(destination)


def run(request, progress_callback=None):
    global active_download_control
    action = request.get("action")
    if action == "download-control":
        with download_control_lock:
            control = active_download_control
        if control is None:
            raise ValueError("目前沒有進行中的下載。")
        control.command(str(request.get("command") or ""), request.get("songIds") or [])
        return {}
    if action == "sources":
        return {
            "sources": [
                {"name": name, "disabledReason": DISABLED_SOURCES.get(name)}
                for name in SOURCES if name not in DISABLED_SOURCES
            ]
        }

    output_dir = str(request.get("outputDir") or (ROOT / "Downloads"))
    search_records_dir = str(Path(output_dir) / SEARCH_RECORDS_FOLDER)
    music_dir = str(Path(output_dir) / MUSIC_FOLDER)
    search_limit = int(request.get("searchLimit") or 5)
    if search_limit < 5 or search_limit > 300 or search_limit % 5 != 0:
        raise ValueError("每平台搜尋上限須為 5 至 300 之間的 5 的倍數。")
    sources = request.get("sources") or musicdl_module.DEFAULT_MUSIC_SOURCES
    blocked = [name for name in sources if name in DISABLED_SOURCES]
    if blocked:
        raise ValueError("此桌面版已停用以下音樂來源：" + ", ".join(blocked))

    search_started_at = None
    if action == "search":
        keyword = str(request.get("keyword") or "").strip()
        if not keyword:
            raise ValueError("請輸入歌曲名稱或關鍵字。")
        search_started_at = time.monotonic()
        if progress_callback:
            progress_callback({
                "event": "search-progress",
                "phase": "initializing",
                "activeSources": sources,
                "elapsedSeconds": 0,
            })

    if action == "play":
        ids = request.get("ids", [])
        song = cached_songs.get(ids[0]) if len(ids) == 1 else None
        if song is None:
            raise ValueError("找不到播放項目，請重新搜尋後再試。")
        url = song.download_url
        if not isinstance(url, str) or not url.startswith(("http://", "https://")):
            raise ValueError("此結果沒有可直接播放的音源網址。")
        if not isinstance(song.download_url_status, dict) or not song.download_url_status.get("ok"):
            raise ValueError("此結果的音源目前不可用，請重新搜尋或選擇其他結果。")
        headers = {str(key): str(value) for key, value in (song.default_download_headers or {}).items()}
        if song.default_download_cookies:
            cookie = "; ".join(f"{key}={value}" for key, value in song.default_download_cookies.items())
            if cookie:
                headers["Cookie"] = cookie
        return {"url": url, "headers": headers, "title": song.song_name or ""}

    client = make_client(
        sources,
        search_records_dir,
        fast_search=action == "search",
        search_limit=search_limit,
    ) if action in {"search", "playlist"} else None

    if action == "search":
        items, timed_out_count = search_sources(client, keyword, progress_callback, music_dir, search_started_at)
        return {"items": items, "timedOutCount": timed_out_count}

    if action == "playlist":
        playlist_url = str(request.get("playlistUrl") or "").strip()
        if not playlist_url:
            raise ValueError("請輸入歌單網址。")
        items = flatten(client.parseplaylist(playlist_url))
        for song in items:
            song.work_dir = music_dir
        return {"items": [serialize_song(song) for song in items]}

    if action == "download":
        selected = [cached_songs[item_id] for item_id in request.get("ids", []) if item_id in cached_songs]
        if not selected:
            raise ValueError("找不到可下載的選取項目，請重新搜尋後再試。")
        blocked = [song.source for song in selected if song.source in DISABLED_SOURCES]
        if blocked:
            raise ValueError("此桌面版已停用以下音樂來源：" + ", ".join(dict.fromkeys(blocked)))
        assign_unique_download_paths(flatten(selected), music_dir)

        control = DownloadControl(request.get("ids", []), lambda event: progress_callback({"event": "download-status", **event}) if progress_callback else None)
        def report_download(event):
            song = event.pop("song")
            control.update(getattr(song, "_musicdl_song_id", ""), {
                "songId": getattr(song, "_musicdl_song_id", ""),
                "songName": song.song_name or "", "artists": song.singers or "",
                "format": song.ext or "", "source": song.source or "", **event,
            })

        for item_id in request.get("ids", []):
            if (song := cached_songs.get(item_id)) is not None:
                song._musicdl_song_id = item_id
                report_download({"song": song, "status": "downloading", "reason": "", "downloadedBytes": 0, "totalBytes": 0})

        download_client = musicdl_module.MusicClient(
            music_sources=list(dict.fromkeys(song.source for song in selected if song.source)),
        )
        with download_control_lock:
            active_download_control = control
        try:
            downloaded = download_client.download(selected, progress_callback=report_download, download_control=control)
        finally:
            with download_control_lock:
                if active_download_control is control:
                    active_download_control = None
        move_download_records(music_dir, search_records_dir)
        return {
            "downloadedCount": len(downloaded),
            "paths": [song.save_path for song in downloaded if song.save_path],
        }

    raise ValueError(f"不支援的操作：{action}")


def main():
    protocol_output = sys.__stdout__
    sys.stdout = sys.stderr
    output_lock = Lock()

    def emit(message):
        with output_lock:
            print(json.dumps(message, ensure_ascii=False), file=protocol_output, flush=True)

    for line in sys.stdin:
        try:
            request = json.loads(line)
            request_id = request.pop("requestId", "")

            def execute(request=request, request_id=request_id):
                try:
                    data = run(request, progress_callback=lambda event: emit({**event, "requestId": request_id}))
                    emit({"ok": True, **data, "requestId": request_id})
                except Exception as error:
                    print(f"{error}\n{traceback.format_exc()}", file=sys.stderr, flush=True)
                    emit({"ok": False, "error": str(error), "requestId": request_id})

            Thread(target=execute, daemon=True).start()
        except Exception as error:
            print(f"{error}\n{traceback.format_exc()}", file=sys.stderr, flush=True)
            emit({"ok": False, "error": str(error)})


if __name__ == "__main__":
    main()
