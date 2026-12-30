"""Describes the build that runs a test, from the variables that CI systems set.

It never reads a variable that can hold a secret, and never says the name of the computer or the user.
"""

from __future__ import annotations

import locale
import os
import platform
import time
from collections.abc import Callable
from dataclasses import dataclass
from functools import cache
from pathlib import Path
from typing import TypeAlias
from urllib.parse import quote

Source: TypeAlias = tuple[str, int]
"""A file and a line in it."""

_custom: dict[str, str] = {}


def set_environment(name: str, value: str | None) -> None:
    """Adds a line about the tested system to every bug report, such as its address or version.

    Call it once before the tests run, for example in ``conftest.py``. None removes the line. The value is
    masked as all other text, but don't put secrets in it.
    """
    if value is None:
        _custom.pop(name, None)
    else:
        _custom[name] = value


@dataclass(frozen=True)
class BuildEnvironment:
    system: str = ""
    repository: str = ""
    branch: str = ""
    commit: str = ""
    build: str = ""
    root: str = ""
    source: str = ""
    """The address of the source at this commit, to which a path can be added."""

    @staticmethod
    def read() -> BuildEnvironment:
        if _get("GITHUB_ACTIONS"):
            repository = f"{_get('GITHUB_SERVER_URL')}/{_get('GITHUB_REPOSITORY')}"
            return BuildEnvironment(
                system="GitHub Actions",
                repository=_get("GITHUB_REPOSITORY"),
                branch=_get("GITHUB_HEAD_REF") or _get("GITHUB_REF_NAME"),
                commit=_get("GITHUB_SHA"),
                build=f"{repository}/actions/runs/{_get('GITHUB_RUN_ID')}",
                root=_get("GITHUB_WORKSPACE"),
                source=f"{repository}/blob/{_get('GITHUB_SHA')}/",
            )
        if _get("TF_BUILD"):
            project = quote(_get("SYSTEM_TEAMPROJECT"), safe="")
            return BuildEnvironment(
                system="Azure Pipelines",
                repository=_get("BUILD_REPOSITORY_NAME"),
                branch=_get("SYSTEM_PULLREQUEST_SOURCEBRANCH") or _get("BUILD_SOURCEBRANCHNAME"),
                commit=_get("BUILD_SOURCEVERSION"),
                build=f"{_get('SYSTEM_COLLECTIONURI')}{project}/_build/results?buildId={_get('BUILD_BUILDID')}",
                root=_get("BUILD_SOURCESDIRECTORY"),
            )
        if _get("GITLAB_CI"):
            return BuildEnvironment(
                system="GitLab CI",
                repository=_get("CI_PROJECT_PATH"),
                branch=_get("CI_COMMIT_REF_NAME"),
                commit=_get("CI_COMMIT_SHA"),
                build=_get("CI_JOB_URL"),
                root=_get("CI_PROJECT_DIR"),
                source=f"{_get('CI_PROJECT_URL')}/-/blob/{_get('CI_COMMIT_SHA')}/",
            )
        if _get("JENKINS_URL"):
            return BuildEnvironment(
                system="Jenkins",
                branch=_get("BRANCH_NAME") or _get("GIT_BRANCH"),
                commit=_get("GIT_COMMIT"),
                build=_get("BUILD_URL"),
                root=_get("WORKSPACE"),
            )
        return BuildEnvironment()

    def describe(self) -> list[tuple[str, str]]:
        lines = [
            *_custom.items(),
            ("Repository", self.repository),
            ("Branch", self.branch),
            ("Commit", self.commit),
            ("Build", self.build and f"{self.build} ({self.system})"),
            ("System", f"{_system()}, {platform.machine()}"),
            ("Runtime", f"{platform.python_implementation()} {platform.python_version()}".removeprefix("C")),
            ("Culture", f"{locale.getlocale()[0] or 'C'}, time zone {time.tzname[0]}"),
        ]
        return [(name, value) for name, value in lines if value.strip()]

    def link(self, source: Source, code: Callable[[str], str]) -> str:
        """Writes a file and line, as a link when the CI system says where the source is."""
        file, line = source
        text = code(f"{self.shorten(file)}:{line}")
        relative = self._relative(file)
        return f"[{text}]({self.source}{quote(relative)}#L{line})" if relative and self.source else text

    def shorten(self, file: str) -> str:
        """Leaves out the folders above the repository, or all folders when that is not known.

        A full path often contains the name of a person.
        """
        return self._relative(file) or file.replace("\\", "/").rpartition("/")[2]

    def is_own(self, file: str) -> bool:
        """Whether a file belongs to the repository, and not to an installed package."""
        relative = self._relative(file)
        return relative is not None and "site-packages/" not in relative

    def _relative(self, file: str) -> str | None:
        file = file.replace("\\", "/")
        root = (self.root or _find_repository(file) or "").replace("\\", "/").rstrip("/")
        return file[len(root) + 1 :] if root and file.lower().startswith(f"{root.lower()}/") else None


@cache
def _find_repository(file: str) -> str | None:
    # .git is a file in a worktree or a submodule.
    return next((str(folder) for folder in Path(file).parents if (folder / ".git").exists()), None)


@cache
def _system() -> str:
    if platform.system() == "Darwin":
        return f"macOS {platform.mac_ver()[0]}"
    try:
        return platform.freedesktop_os_release()["PRETTY_NAME"]
    except (OSError, KeyError):
        return f"{platform.system()} {platform.release()}"


def _get(variable: str) -> str:
    return os.environ.get(variable, "").strip()
