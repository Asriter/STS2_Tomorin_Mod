extends SceneTree

func _initialize():
    call_deferred("verify")

func fail(message):
    push_error(message)
    quit(1)

func verify():
    var args = OS.get_cmdline_user_args()
    if args.size() != 1 or not ProjectSettings.load_resource_pack(args[0]):
        fail("Could not mount exported PCK")
        return
    var path = "res://STS2_Tomorin_Mod/sound/music/"
    var data = JSON.parse_string(FileAccess.get_file_as_string(path + "character_playlists.json"))
    if data == null or data.version != 1:
        fail("Missing or invalid playlist manifest")
        return
    for character in ["tomorin"]:
        if data[character].size() == 0:
            fail("Empty placeholder playlist")
            return
        for track in data[character]:
            var original = load(path + track + ".mp3") as AudioStreamMP3
            if original == null or original.get_length() <= 0:
                fail("MP3 missing or invalid: " + track)
                return
            var original_loop = original.loop
            var copy = original.duplicate() as AudioStreamMP3
            copy.loop = false
            if original.loop != original_loop:
                fail("Changing playlist loop mutated Boss resource")
                return
            var player = AudioStreamPlayer.new()
            root.add_child(player)
            player.stream = copy
            var completions = [0]
            player.finished.connect(func(): completions[0] += 1)
            player.play(maxf(0.0, copy.get_length() - 0.1))
            await create_timer(1.0).timeout
            if completions[0] != 1:
                fail("Natural Finished was not emitted once for " + track)
                return
            player.queue_free()
            print("VERIFIED ", character, " -> ", track, " duration=", copy.get_length(), " boss_loop=", original_loop)
    for language in ["eng", "zhs"]:
        var settings = JSON.parse_string(FileAccess.get_file_as_string("res://STS2_Tomorin_Mod/localization/" + language + "/settings_ui.json"))
        if settings == null or not settings.has("STS2_TOMORIN_MOD-USE_MOD_BGM.hover.desc"):
            fail("Missing config localization: " + language)
            return
    print("BGM_PCK_OK")
    quit(0)
