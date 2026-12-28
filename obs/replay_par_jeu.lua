-- Replay rangé par jeu, à la manière de ShadowPlay.
-- Raccourci (Alt+F10 par défaut) : sauvegarde le tampon de relecture, puis range le fichier dans
-- <dossier d'enregistrement>\<Jeu>\<Jeu> AAAA.MM.JJ - HH.MM.SS.DVR.mp4
-- Jeu : exécutable capté par la source « Capture de jeu » (nom pris dans jeux.txt, sinon titre de
-- sa fenêtre) ; rien de capté : fenêtre au premier plan si son exécutable est dans jeux.txt ;
-- sinon « Desktop », comme ShadowPlay.
-- Clip rangé : le tampon est vidé (arrêté puis relancé), le clip suivant repart de zéro.
-- Pour l'overlay Témoin, chaque clip est annoncé dans clip-en-cours.txt, à côté du script : le jeu
-- dès Alt+F10, puis la place du clip une fois rangé (OBS ne dit ni l'un ni l'autre).

obs = obslua
local ffi = require("ffi")

ffi.cdef [[
typedef void* HWND;
typedef void* HANDLE;
typedef unsigned long DWORD;
typedef int BOOL;
HWND GetForegroundWindow(void);
DWORD GetWindowThreadProcessId(HWND hWnd, DWORD* lpdwProcessId);
int GetWindowTextW(HWND hWnd, uint16_t* lpString, int nMaxCount);
HANDLE OpenProcess(DWORD dwDesiredAccess, BOOL bInheritHandle, DWORD dwProcessId);
BOOL QueryFullProcessImageNameW(HANDLE hProcess, DWORD dwFlags, uint16_t* lpExeName, DWORD* lpdwSize);
BOOL CloseHandle(HANDLE hObject);
int MultiByteToWideChar(unsigned int CodePage, DWORD dwFlags, const char* s, int cb, uint16_t* w, int cch);
int WideCharToMultiByte(unsigned int CodePage, DWORD dwFlags, const uint16_t* w, int cch, char* s, int cb, const char* d, BOOL* u);
BOOL MoveFileExW(const uint16_t* from, const uint16_t* to, DWORD dwFlags);
BOOL CreateDirectoryW(const uint16_t* lpPathName, void* lpSecurityAttributes);
DWORD GetFileAttributesW(const uint16_t* lpFileName);
DWORD GetLastError(void);
BOOL PlaySoundW(const uint16_t* pszSound, void* hmod, DWORD fdwSound);
]]

local C = ffi.C
local winmm = ffi.load("winmm")

local SOURCE_JEU = "Jeu"
local HOTKEY_NOM = "replay_par_jeu.sauver"
local SON_OK = "C:\\Windows\\Media\\Speech On.wav"
local SON_ERREUR = "C:\\Windows\\Media\\Windows Critical Stop.wav"

local hotkey_id = obs.OBS_INVALID_HOTKEY_ID
local capte = nil -- { exe = , titre = } tant que la capture de jeu est accrochée
local clip_en_cours = nil -- { jeu = , quand = } d'Alt+F10 à la fin de la sauvegarde
local DELAI_CLIP = 60 -- s ; une sauvegarde jamais confirmée ne bloque pas Alt+F10 plus longtemps
local source_branchee = nil

-- UTF-8 <-> UTF-16 ----------------------------------------------------------------------------
local function W(s)
	local n = C.MultiByteToWideChar(65001, 0, s, -1, nil, 0)
	local buf = ffi.new("uint16_t[?]", n)
	C.MultiByteToWideChar(65001, 0, s, -1, buf, n)
	return buf
end

local function U(buf, len)
	if len <= 0 then return "" end
	local n = C.WideCharToMultiByte(65001, 0, buf, len, nil, 0, nil, nil)
	local out = ffi.new("char[?]", n)
	C.WideCharToMultiByte(65001, 0, buf, len, out, n, nil, nil)
	return ffi.string(out, n)
end

local function log(msg)
	obs.script_log(obs.LOG_INFO, msg)
end

local function son(chemin)
	winmm.PlaySoundW(W(chemin), nil, 0x20001) -- SND_FILENAME | SND_ASYNC
end

-- Table exe -> nom ----------------------------------------------------------------------------
local function lire_jeux()
	local t = {}
	local f = io.open(script_path() .. "jeux.txt", "r")
	if not f then return t end
	for ligne in f:lines() do
		ligne = ligne:gsub("^\239\187\191", "")
		if not ligne:match("^%s*#") then
			local exe, nom = ligne:match("^%s*([^=]-)%s*=%s*(.-)%s*$")
			if exe and exe ~= "" and nom ~= "" then t[exe:lower()] = nom end
		end
	end
	f:close()
	return t
end

local function noter_exe_inconnu(exe, titre)
	local chemin = script_path() .. "jeux-vus.txt"
	local f = io.open(chemin, "r")
	if f then
		for ligne in f:lines() do
			if ligne:lower():match("^" .. exe:lower():gsub("%p", "%%%0") .. "=") then f:close() return end
		end
		f:close()
	end
	f = io.open(chemin, "a")
	if f then f:write(exe .. "=" .. titre .. "\n") f:close() end
end

local function nettoyer(nom)
	nom = nom:gsub("\226\132\162", ""):gsub("\194\174", ""):gsub("\194\169", "") -- ™ ® ©
	nom = nom:gsub('[<>:"/\\|%?%*%c]', " ")
	nom = nom:gsub("^%s+", ""):gsub("[%s%.]+$", "")
	return nom
end

local function nom_du_jeu(exe, titre, exiger_connu)
	local jeux = lire_jeux()
	if exe and exe ~= "" then
		local nom = jeux[exe:lower()]
		if nom then return nettoyer(nom) end
		if exiger_connu then return nil end
		noter_exe_inconnu(exe, titre or "")
		local t = nettoyer(titre or "")
		if t ~= "" then return t end
		return nettoyer((exe:gsub("%.[Ee][Xx][Ee]$", "")))
	end
	return nil
end

-- Fenêtre au premier plan ---------------------------------------------------------------------
local function premier_plan()
	local hwnd = C.GetForegroundWindow()
	if hwnd == nil then return "", "" end
	local tbuf = ffi.new("uint16_t[512]")
	local titre = U(tbuf, C.GetWindowTextW(hwnd, tbuf, 512))
	local pid = ffi.new("DWORD[1]")
	C.GetWindowThreadProcessId(hwnd, pid)
	local exe = ""
	local h = C.OpenProcess(0x1000, 0, pid[0]) -- PROCESS_QUERY_LIMITED_INFORMATION
	if h ~= nil then
		local pbuf = ffi.new("uint16_t[1024]")
		local taille = ffi.new("DWORD[1]", 1024)
		if C.QueryFullProcessImageNameW(h, 0, pbuf, taille) ~= 0 then
			exe = U(pbuf, taille[0]):match("([^\\]+)$") or ""
		end
		C.CloseHandle(h)
	end
	return exe, titre
end

local function jeu_actuel()
	if capte and capte.exe ~= "" then
		return nom_du_jeu(capte.exe, capte.titre, false) or "Desktop"
	end
	local exe, titre = premier_plan()
	return nom_du_jeu(exe, titre, true) or "Desktop"
end

-- Capture de jeu : accrochée ou non -----------------------------------------------------------
local function sur_accroche(cd)
	capte = {
		exe = obs.calldata_string(cd, "executable") or "",
		titre = obs.calldata_string(cd, "title") or "",
	}
	log("Capture de jeu accrochée : " .. capte.exe .. " (" .. capte.titre .. ")")
end

local function sur_decroche(cd)
	capte = nil
end

local function brancher_source()
	local src = obs.obs_get_source_by_name(SOURCE_JEU)
	if src == nil then
		log("Source « " .. SOURCE_JEU .. " » introuvable : seule la fenêtre au premier plan servira")
		return
	end
	local uuid = obs.obs_source_get_uuid(src)
	if source_branchee ~= uuid then
		local sh = obs.obs_source_get_signal_handler(src)
		obs.signal_handler_connect(sh, "hooked", sur_accroche)
		obs.signal_handler_connect(sh, "unhooked", sur_decroche)
		source_branchee = uuid
	end
	obs.obs_source_release(src)
end

-- Annonce à l'overlay ------------------------------------------------------------------------
local function annoncer(champs)
	local f = io.open(script_path() .. "clip-en-cours.txt", "w")
	if not f then return end
	for _, cle in ipairs({ "quand", "jeu", "source", "fichier", "erreur" }) do
		if champs[cle] then f:write(cle .. "=" .. tostring(champs[cle]) .. "\n") end
	end
	f:close()
end

-- Rangement -----------------------------------------------------------------------------------
local function existe(chemin)
	return C.GetFileAttributesW(W(chemin)) ~= 0xFFFFFFFF
end

-- Rend vrai si le clip est rangé dans le dossier de son jeu.
local function ranger(chemin, item)
	if not chemin or chemin == "" then return false end
	local dossier, ext = chemin:match("^(.*)[\\/][^\\/]*(%.[^%.\\/]+)$")
	if not dossier then
		log("Chemin du replay illisible : " .. chemin)
		return false
	end
	local cible_dossier = dossier .. "\\" .. item.jeu
	C.CreateDirectoryW(W(cible_dossier), nil)
	local base = cible_dossier .. "\\" .. item.jeu .. " " .. os.date("%Y.%m.%d - %H.%M.%S", item.quand) .. ".DVR"
	local cible = base .. ext
	local i = 2
	while existe(cible) do
		cible = base .. " (" .. i .. ")" .. ext
		i = i + 1
	end
	if C.MoveFileExW(W(chemin), W(cible), 0x2) ~= 0 then -- MOVEFILE_COPY_ALLOWED
		log("Replay rangé : " .. cible)
		annoncer({ quand = item.quand, jeu = item.jeu, source = chemin, fichier = cible })
		return true
	else
		son(SON_ERREUR)
		obs.script_log(obs.LOG_WARNING, "Replay non rangé (erreur " .. C.GetLastError() .. ") : " .. chemin)
		annoncer({ quand = item.quand, jeu = item.jeu, source = chemin, fichier = chemin, erreur = "rangement" })
		return false
	end
end

-- Vidage du tampon ----------------------------------------------------------------------------
-- OBS ne sait pas vider son tampon : l'arrêter puis le relancer. Une minuterie fait les deux, hors
-- des événements d'OBS.
local PAS_VIDAGE = 50 -- ms
local ESSAIS_VIDAGE = 200 -- 10 s
local vidage = nil -- nil, "arret" ou "relance"
local essais = 0

local function finir_vidage()
	obs.timer_remove(suivre_vidage)
	vidage = nil
end

function suivre_vidage() -- globale : finir_vidage la retire
	essais = essais + 1
	if essais > ESSAIS_VIDAGE then
		finir_vidage()
		son(SON_ERREUR)
		obs.script_log(obs.LOG_WARNING, "Tampon non vidé après le clip : arrêt ou relance sans effet")
	elseif vidage == "arret" then
		if essais == 1 then obs.obs_frontend_replay_buffer_stop() end
	elseif vidage == "relance" and essais % 20 == 1 then -- un essai par seconde
		obs.obs_frontend_replay_buffer_start()
	end
end

local function vider_tampon()
	if vidage then return end
	vidage = "arret"
	essais = 0
	obs.timer_add(suivre_vidage, PAS_VIDAGE)
end

local function sur_evenement(ev)
	if ev == obs.OBS_FRONTEND_EVENT_FINISHED_LOADING or ev == obs.OBS_FRONTEND_EVENT_SCENE_COLLECTION_CHANGED then
		source_branchee = nil
		capte = nil
		brancher_source()
	elseif ev == obs.OBS_FRONTEND_EVENT_REPLAY_BUFFER_SAVED then
		-- Sauvegarde par un autre raccourci que le nôtre : jeu lu maintenant.
		local item = clip_en_cours
		clip_en_cours = nil
		local range = ranger(obs.obs_frontend_get_last_replay(), item or { jeu = jeu_actuel(), quand = os.time() })
		if item and range then vider_tampon() end
	elseif ev == obs.OBS_FRONTEND_EVENT_REPLAY_BUFFER_STOPPED then
		clip_en_cours = nil
		if vidage == "arret" then
			vidage = "relance"
			essais = 0
		end
	elseif ev == obs.OBS_FRONTEND_EVENT_REPLAY_BUFFER_STARTED then
		if vidage then
			finir_vidage()
			log("Tampon vidé après le clip")
		end
	elseif ev == obs.OBS_FRONTEND_EVENT_SCRIPTING_SHUTDOWN then
		if vidage then finir_vidage() end
	end
end

local function sur_raccourci(appuye)
	if not appuye then return end
	-- Second appui pendant la sauvegarde ou le vidage : le clip en cours a déjà tout.
	if vidage or (clip_en_cours and os.time() - clip_en_cours.quand < DELAI_CLIP) then
		log("Clip déjà en cours : appui ignoré")
		return
	end
	if not obs.obs_frontend_replay_buffer_active() then
		son(SON_ERREUR)
		obs.script_log(obs.LOG_WARNING, "Tampon de relecture arrêté : rien à sauvegarder")
		annoncer({ quand = os.time(), erreur = "tampon arrêté" })
		return
	end
	local item = { jeu = jeu_actuel(), quand = os.time() }
	clip_en_cours = item
	annoncer(item)
	obs.obs_frontend_replay_buffer_save()
	son(SON_OK)
end

-- Cycle de vie du script ----------------------------------------------------------------------
function script_description()
	return "Sauvegarde le replay et le range dans un sous-dossier au nom du jeu, comme ShadowPlay. " ..
		"Noms des jeux : jeux.txt, à côté du script."
end

function script_load(settings)
	hotkey_id = obs.obs_hotkey_register_frontend(HOTKEY_NOM, "Sauvegarder le replay (rangé par jeu)", sur_raccourci)
	local arr = obs.obs_data_get_array(settings, HOTKEY_NOM)
	if obs.obs_data_array_count(arr) == 0 then
		obs.obs_data_array_release(arr)
		arr = obs.obs_data_array_create()
		local touche = obs.obs_data_create()
		obs.obs_data_set_string(touche, "key", "OBS_KEY_F10")
		obs.obs_data_set_bool(touche, "alt", true)
		obs.obs_data_array_push_back(arr, touche)
		obs.obs_data_release(touche)
	end
	obs.obs_hotkey_load(hotkey_id, arr)
	obs.obs_data_array_release(arr)
	obs.obs_frontend_add_event_callback(sur_evenement)
	brancher_source() -- script rechargé alors qu'OBS tourne déjà
end

function script_save(settings)
	local arr = obs.obs_hotkey_save(hotkey_id)
	obs.obs_data_set_array(settings, HOTKEY_NOM, arr)
	obs.obs_data_array_release(arr)
end
