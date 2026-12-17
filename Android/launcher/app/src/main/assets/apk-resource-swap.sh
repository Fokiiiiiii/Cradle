#!/system/bin/sh
set -eu
set -o pipefail

package=$1
operation=$2
expected_index=${3:-}
case "$package" in
    com.kurogame.*|com.herogame.*) ;;
    *) exit 2 ;;
esac
printf '%s\n' "$package" | grep -Eq '^com\.(kurogame|herogame)\.(gplay\.)?(punishing\.grayraven\.(en|jp|tw|kr)|haru\.(kuro|hero))$' || exit 2
case "$operation" in hold|restore) ;; *) exit 2 ;; esac

root=/sdcard/Android/data/$package/files
parent=/sdcard/Download/InfiniteLoop/.apk-resource-swap
hold=$parent/$package
lock=/data/local/tmp/.cradle-apk-resource-$package.lock
test ! -L "$parent"
test ! -L "$lock"
mkdir -p "$parent"
exec 9>"$lock"
flock -n 9 9>&9
test ! -L "$hold"
test ! -L "$root"
trees="document download config preload"

verify_matrix() {
    matrix=$1/document/matrix
    if [ ! -e "$matrix" ] && [ ! -L "$matrix" ]; then
        test ! -e "$1/document/ver"
        return
    fi
    test ! -L "$1/document" && test -d "$matrix" && test ! -L "$matrix" || return 1
    if [ ! -s "$matrix/index" ] || [ -L "$matrix/index" ]; then
        test ! -e "$1/document/ver" && [ -z "$(find "$matrix" -mindepth 1 -maxdepth 1 -print -quit)" ]
        return
    fi
    printf '%s\n' "$expected_index" | grep -Eq '^[a-f0-9]{40}$' || return 1
    digest=$(sha1sum "$matrix/index") || return 1
    [ "${digest%% *}" = "$expected_index" ]
}

index_mismatch() {
    printf 'CRADLE_APK_RESOURCES_INDEX_MISMATCH\n'
    exit 6
}

allow_game_access() {
    for tree in $trees; do
        path=$root/$tree
        if [ -d "$path" ] && [ ! -L "$path" ]; then
            find "$path" -user shell \( -type d -o -type f \) -print0 | xargs -0 -r -n 1024 chmod o+rwX
        fi
    done
}

stop_game() {
    am force-stop "$package"
    if pidof "$package" >/dev/null 2>&1; then exit 3; fi
}

move_tree() {
    src=$1
    dst=$2
    if [ ! -e "$src" ]; then return; fi
    if [ ! -d "$src" ] || [ -L "$src" ] || [ -L "$dst" ]; then exit 4; fi
    if [ ! -e "$dst" ]; then
        mv "$src" "$dst"
        return
    fi
    test -d "$dst"
    set -- "$src"/* "$src"/.[!.]* "$src"/..?*
    for entry do
        if [ ! -e "$entry" ] && [ ! -L "$entry" ]; then continue; fi
        target=$dst/${entry##*/}
        if [ -L "$entry" ] || [ -L "$target" ]; then exit 4; fi
        if [ -d "$entry" ]; then
            (move_tree "$entry" "$target")
        elif [ -f "$entry" ]; then
            if [ -e "$target" ]; then
                if [ ! -f "$target" ] || ! cmp -s "$entry" "$target"; then
                    printf 'Conflicting resource: %s\n' "${entry##*/}" >&2
                    exit 5
                fi
                rm "$entry"
            else
                mv "$entry" "$target"
            fi
        else
            exit 4
        fi
    done
    rmdir "$src"
}

if [ "$operation" = hold ]; then
    verify_matrix "$root" || index_mismatch
    stop_game
    verify_matrix "$root" || index_mismatch
    mkdir -p "$hold"
    test ! -e "$hold/.restoring"
    for tree in $trees; do
        move_tree "$root/$tree" "$hold/$tree"
    done
    touch "$hold/.held"
    printf 'CRADLE_APK_RESOURCES_HELD\n'
else
    if [ -d "$hold" ]; then
        stop_game
        mkdir -p "$root"
        if [ -e "$hold/.held" ] && [ ! -e "$hold/.restoring" ]; then
            verify_matrix "$hold" || index_mismatch
            for tree in $trees; do
                if [ -d "$hold/$tree" ] && [ -e "$root/$tree" ]; then
                    rmdir "$root/$tree" || exit 5
                fi
            done
        fi
        touch "$hold/.restoring"
        for tree in $trees; do
            move_tree "$hold/$tree" "$root/$tree"
        done
        allow_game_access
        rm -f "$hold/.held" "$hold/.restoring"
        rmdir "$hold"
    fi
    printf 'CRADLE_APK_RESOURCES_RESTORED\n'
fi
