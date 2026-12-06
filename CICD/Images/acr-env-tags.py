#!/usr/bin/env python3
"""List environment-specific Azure Container Registry tags, newest first."""

import argparse
import json
import subprocess
import sys


def command_message(result: subprocess.CompletedProcess[str]) -> str:
    return f"{result.stderr}\n{result.stdout}".lower()


def registry_is_missing(result: subprocess.CompletedProcess[str]) -> bool:
    message = command_message(result)
    return (
        "could not connect to the registry" in message
        or "verify that the registry exists" in message
        or "microsoft.containerregistry/registries" in message and "could not be found" in message
    )


def repository_is_missing(result: subprocess.CompletedProcess[str]) -> bool:
    message = command_message(result)
    return "could not find" in message or "not found" in message or "repositorynotfound" in message


def show_tags(acr: str, repository: str) -> tuple[list[dict], bool]:
    result = subprocess.run(
        [
            "az",
            "acr",
            "repository",
            "show-tags",
            "--name",
            acr,
            "--repository",
            repository,
            "--orderby",
            "time_desc",
            "--detail",
            "-o",
            "json",
        ],
        text=True,
        capture_output=True,
    )
    if result.returncode != 0:
        if registry_is_missing(result) or repository_is_missing(result):
            return [], registry_is_missing(result)
        sys.stderr.write(result.stderr)
        raise SystemExit(result.returncode)
    return json.loads(result.stdout or "[]"), False


def env_tags(tags: list[dict], environment: str) -> list[dict]:
    prefix = environment.lower()
    matched = [
        tag
        for tag in tags
        if tag["name"] == prefix or tag["name"].startswith(prefix + "-")
    ]
    matched.sort(key=lambda tag: tag.get("lastUpdateTime") or "", reverse=True)
    return matched


def image_name(login_server: str, repository: str, tag: str) -> str:
    return f"{login_server}/{repository}:{tag}"


def unique_images(tags: list[dict], login_server: str, repository: str) -> list[str]:
    seen: set[str] = set()
    images: list[str] = []
    for tag in tags:
        digest = tag.get("digest") or tag["name"]
        if digest in seen:
            continue
        seen.add(digest)
        images.append(image_name(login_server, repository, tag["name"]))
    return images


def newest_image(tags: list[dict], environment: str, login_server: str, repository: str) -> str:
    if not tags:
        return ""
    newest = tags[0]
    same_digest = [tag for tag in tags if tag.get("digest") == newest.get("digest")]
    prefix = environment.lower()
    dated = [tag for tag in same_digest if tag["name"] != prefix]
    chosen = dated[0] if dated else newest
    return image_name(login_server, repository, chosen["name"])


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--acr", required=True)
    parser.add_argument("--login-server", required=True)
    parser.add_argument("--environment", required=True)
    parser.add_argument("--repository", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args()

    all_tags, registry_missing = show_tags(args.acr, args.repository)
    matched = env_tags(all_tags, args.environment)
    matched_names = {tag["name"] for tag in matched}
    others = [tag for tag in all_tags if tag["name"] not in matched_names]
    others.sort(key=lambda tag: tag.get("lastUpdateTime") or "", reverse=True)
    payload = {
        "repository": args.repository,
        "registryFound": not registry_missing,
        "tags": [
            {
                "name": tag["name"],
                "digest": tag.get("digest", ""),
                "lastUpdateTime": tag.get("lastUpdateTime", ""),
            }
            for tag in matched
        ],
        "newestImage": newest_image(matched, args.environment, args.login_server, args.repository),
        "images": unique_images(matched, args.login_server, args.repository),
        "otherTags": [
            {
                "name": tag["name"],
                "digest": tag.get("digest", ""),
                "lastUpdateTime": tag.get("lastUpdateTime", ""),
            }
            for tag in others
        ],
    }
    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(payload, handle)

    if registry_missing:
        print(f"Registry {args.acr} was not found. Nothing to delete.")
        return
    print(f"{args.repository}: {len(matched)} tag(s) for {args.environment}, newest first")
    if not matched:
        print("No tags for this environment.")
        return
    for index, tag in enumerate(matched, start=1):
        print(f"{index}. {tag['name']}  {tag.get('lastUpdateTime', '')}")
    print(f"Newest image: {payload['newestImage']}")
    if others:
        print("Other tags, newest first, not deleted with this environment:")
        for tag in others:
            print(f"- {tag['name']}  {tag.get('lastUpdateTime', '')}")


if __name__ == "__main__":
    main()
