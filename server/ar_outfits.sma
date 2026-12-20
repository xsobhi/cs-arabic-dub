// Arabic Dub outfits: more characters to choose from, for the host's listen server (CS 1.6 and CZ).
//
// The game's own character menu (4 per team, 5 in Condition Zero) is replaced by one Arabic menu
// that lists the stock characters followed by the extra characters the installer downloads on the
// player's PC (models/player/ar_*, see tools/Outfits.cs). Bots wear a random one. Type /zi (or
// /outfit) in chat to change outfit later. Players who have the models too (the dub installed) see
// them; everyone else sees the stock character. To make every client download them from the host
// instead, set "download 1" in addons/amxmodx/configs/ar_outfits.ini (the installer's friends option;
// about 50 MB in all).
//
// Build: dubtool outfitinc build\ar_outfits_text.inc, then amxxpc (see build.ps1).

#include <amxmodx>
#include <cstrike>
#include "ar_outfits_text.inc"

#define MAX_ENTRIES 24
#define PER_PAGE 7                   // more than 9 entries: keys 1-7, 8 back, 9 more; key 0 is auto-select (joining) or exit (later)
#define TEAM_T 1
#define TEAM_CT 2
#define VGUI_CLASS_T 26
#define VGUI_CLASS_CT 27

new const STOCK_T[][]  = { "terror", "leet", "arctic", "guerilla", "militia" };
new const STOCK_CT[][] = { "urban", "gsg9", "sas", "gign", "spetsnaz" };
new const STOCK_T_NAME[][]  = { "PHOENIX CONNEXION", "ELITE CREW", "ARCTIC AVENGERS", "GUERILLA WARFARE", "MIDWEST MILITIA" };
new const STOCK_CT_NAME[][] = { "SEAL TEAM 6", "GSG-9", "SAS", "GIGN", "SPETSNAZ" };

// menu entries per team: stock characters first, then the outfits whose model is present
new g_count[3], g_stock[3]
new g_model[3][MAX_ENTRIES][32]
new g_name[3][MAX_ENTRIES][128]
new g_class[3][MAX_ENTRIES]          // joinclass number (an outfit joins as the class of its stock counterpart)

new g_pick[33]                       // entry the player wears, -1 = the game's own model for their class
new g_pickTeam[33]                   // team that entry belongs to
new bool:g_joining[33]               // menu replaces the game's class menu (a choice is required)
new bool:g_hinted[33]
new g_page[33]

public plugin_precache()
{
    new mod[16]; get_modname(mod, charsmax(mod))
    new nstock = equali(mod, "czero") ? 5 : 4

    for (new t = TEAM_T; t <= TEAM_CT; t++)
    {
        g_count[t] = 0
        for (new i = 0; i < nstock; i++)
            AddEntry(t, t == TEAM_T ? STOCK_T[i] : STOCK_CT[i], t == TEAM_T ? STOCK_T_NAME[i] : STOCK_CT_NAME[i], i + 1)
        g_stock[t] = g_count[t]
    }

    // Not precached, a model is shown by the clients that have it and the rest show the stock one.
    // Precached, every client has to download every model before it can join.
    new bool:download = ReadDownloadSetting()
    new path[96]
    for (new o = 0; o < OUTFIT_COUNT; o++)
    {
        formatex(path, charsmax(path), "models/player/%s/%s.mdl", OUTFIT_MODEL[o], OUTFIT_MODEL[o])
        if (!file_exists(path)) continue
        if (download) precache_model(path)
        new t = OUTFIT_TEAM[o]
        AddEntry(t, OUTFIT_MODEL[o], OUTFIT_NAME[o], ClassOf(t, OUTFIT_BASE[o]))
    }
    server_print("[ar_outfits] %d + %d extra characters, client download %s",
        g_count[TEAM_T] - g_stock[TEAM_T], g_count[TEAM_CT] - g_stock[TEAM_CT], download ? "on" : "off")
}

bool:ReadDownloadSetting()
{
    new cfg[160], line[64], key[16], value[8]
    get_localinfo("amxx_configsdir", cfg, charsmax(cfg))
    add(cfg, charsmax(cfg), "/ar_outfits.ini")
    new f = fopen(cfg, "rt")
    if (!f) return false
    new bool:on = false
    while (fgets(f, line, charsmax(line)))
    {
        trim(line)
        if (!line[0] || line[0] == ';' || line[0] == '/') continue
        parse(line, key, charsmax(key), value, charsmax(value))
        if (equali(key, "download")) on = str_to_num(value) != 0
    }
    fclose(f)
    return on
}

AddEntry(t, const model[], const name[], cls)
{
    if (g_count[t] >= MAX_ENTRIES) return
    copy(g_model[t][g_count[t]], charsmax(g_model[][]), model)
    copy(g_name[t][g_count[t]], charsmax(g_name[][]), name)
    g_class[t][g_count[t]] = cls
    g_count[t]++
}

ClassOf(t, const base[])
{
    for (new i = 0; i < g_stock[t]; i++)
        if (equali(g_model[t][i], base)) return g_class[t][i]
    return 1
}

public plugin_init()
{
    register_plugin("Arabic Dub Outfits", "1.1", "cs-arabic-dub")
    register_message(get_user_msgid("VGUIMenu"), "OnVguiMenu")
    register_message(get_user_msgid("ShowMenu"), "OnShowMenu")
    register_menucmd(register_menuid("ArabicDubOutfits"), 1023, "OnMenuKey")
    register_event("ResetHUD", "OnSpawn", "be")
    register_clcmd("say /zi", "CmdOutfit")
    register_clcmd("say_team /zi", "CmdOutfit")
    register_clcmd("say /outfit", "CmdOutfit")
    register_clcmd("say_team /outfit", "CmdOutfit")
    register_clcmd("ar_outfit", "CmdOutfit")
}

public client_putinserver(id)
{
    g_pick[id] = -1; g_pickTeam[id] = 0; g_joining[id] = false; g_hinted[id] = false; g_page[id] = 0;
}

public client_disconnected(id)
{
    g_pick[id] = -1; g_pickTeam[id] = 0; g_joining[id] = false;
}

// ---- the game's class menu -> ours
public OnVguiMenu(msgid, dest, id)
{
    new menu = get_msg_arg_int(1)
    if (menu != VGUI_CLASS_T && menu != VGUI_CLASS_CT) return PLUGIN_CONTINUE
    return Replace(id, menu == VGUI_CLASS_T ? TEAM_T : TEAM_CT)
}

public OnShowMenu(msgid, dest, id)
{
    new text[32]; get_msg_arg_string(4, text, charsmax(text))
    if (equal(text, "#Terrorist_Select")) return Replace(id, TEAM_T)
    if (equal(text, "#CT_Select")) return Replace(id, TEAM_CT)
    return PLUGIN_CONTINUE
}

Replace(id, t)
{
    if (id < 1 || id > 32 || is_user_bot(id) || g_count[t] <= g_stock[t]) return PLUGIN_CONTINUE   // no outfits: keep the game's menu
    g_joining[id] = true
    g_pickTeam[id] = t
    g_page[id] = 0
    set_task(0.1, "TaskShowJoin", id)
    return PLUGIN_HANDLED
}

public TaskShowJoin(id)
{
    if (is_user_connected(id) && g_joining[id]) ShowMenu(id, g_pickTeam[id], true, 0)
}

public CmdOutfit(id)
{
    if (g_joining[id]) { ShowMenu(id, g_pickTeam[id], true, g_page[id]); return PLUGIN_HANDLED; }   // still choosing a character
    new t = get_user_team(id)
    if (t != TEAM_T && t != TEAM_CT) return PLUGIN_HANDLED
    ShowMenu(id, t, false, 0)
    return PLUGIN_HANDLED
}

PerPage(t) { return g_count[t] <= 9 ? 9 : PER_PAGE; }

ShowMenu(id, t, bool:joining, page)
{
    new per = PerPage(t), pages = (g_count[t] + per - 1) / per
    if (page >= pages) page = pages - 1
    if (page < 0) page = 0
    g_page[id] = page

    new body[1024], len, keys = (1<<9)
    len = formatex(body, charsmax(body), "\y%s", joining ? TXT_TITLE : TXT_TITLE_LATER)
    if (pages > 1) len += formatex(body[len], charsmax(body) - len, "  \d%d/%d", page + 1, pages)
    len += formatex(body[len], charsmax(body) - len, "^n^n")
    for (new i = 0; i < per; i++)
    {
        new e = page * per + i
        if (e >= g_count[t]) break
        len += formatex(body[len], charsmax(body) - len, "\r%d.\w %s^n", i + 1, g_name[t][e])
        keys |= (1<<i)
    }
    if (pages > 1)
    {
        len += formatex(body[len], charsmax(body) - len, "^n")
        if (page > 0) { len += formatex(body[len], charsmax(body) - len, "\r8.\w %s^n", TXT_BACK); keys |= (1<<7); }
        if (page < pages - 1) { len += formatex(body[len], charsmax(body) - len, "\r9.\w %s^n", TXT_NEXT); keys |= (1<<8); }
    }
    formatex(body[len], charsmax(body) - len, "^n\r0.\w %s", joining ? TXT_AUTO : TXT_EXIT)
    show_menu(id, keys, body, -1, "ArabicDubOutfits")
}

public OnMenuKey(id, key)
{
    new t = g_pickTeam[id]
    if (!g_joining[id]) t = get_user_team(id)
    if (t != TEAM_T && t != TEAM_CT) return PLUGIN_HANDLED

    new per = PerPage(t), e
    if (key == 9)
    {
        if (!g_joining[id]) return PLUGIN_HANDLED                     // exit
        e = random_num(0, g_count[t] - 1)                             // auto-select: any of them
    }
    else if (per == PER_PAGE && key == 7) { ShowMenu(id, t, g_joining[id], g_page[id] - 1); return PLUGIN_HANDLED; }
    else if (per == PER_PAGE && key == 8) { ShowMenu(id, t, g_joining[id], g_page[id] + 1); return PLUGIN_HANDLED; }
    else
    {
        e = g_page[id] * per + key
        if (key >= per || e >= g_count[t]) { ShowMenu(id, t, g_joining[id], g_page[id]); return PLUGIN_HANDLED; }
    }

    new bool:joining = g_joining[id]
    if (joining)
    {
        g_joining[id] = false
        new num[4]; num_to_str(g_class[t][e], num, charsmax(num))
        engclient_cmd(id, "joinclass", num)
    }
    Wear(id, t, e, joining)
    return PLUGIN_HANDLED
}

// a stock character picked while joining is just that class: the game dresses it
Wear(id, t, e, bool:joining)
{
    g_pick[id] = (joining && e < g_stock[t]) ? -1 : e
    g_pickTeam[id] = t
    Apply(id)
}

Apply(id)
{
    if (!is_user_connected(id)) return
    if (cs_get_user_vip(id)) { cs_reset_user_model(id); return; }   // the VIP keeps the game's VIP model
    new t = g_pickTeam[id], e = g_pick[id]
    if (e < 0) cs_reset_user_model(id)
    else cs_set_user_model(id, g_model[t][e])
}

// ---- spawn: keep the outfit, drop it after a team change, dress the bots
public OnSpawn(id)
{
    if (!is_user_alive(id)) return
    new t = get_user_team(id)
    if (t != TEAM_T && t != TEAM_CT) return

    if (is_user_bot(id))
    {
        if (g_pickTeam[id] != t)
        {
            g_pickTeam[id] = t
            // a third of the bots keep the game's model, the rest wear a random extra character
            g_pick[id] = (g_count[t] > g_stock[t] && random_num(0, 2)) ? random_num(g_stock[t], g_count[t] - 1) : -1
        }
    }
    else
    {
        if (g_pickTeam[id] != t) { g_pick[id] = -1; g_pickTeam[id] = t; }
        if (!g_hinted[id] && g_count[t] > g_stock[t])
        {
            g_hinted[id] = true
            client_print(id, print_chat, "%s", TXT_HINT)
        }
    }
    Apply(id)
}
