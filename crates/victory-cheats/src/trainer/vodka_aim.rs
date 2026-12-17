//! Aiming correction for the VODKA keyboard layout in Story mode.
//! Weapon spread and reticle bloom use separate game calculations. Scale their
//! results for the local weapon while aiming, without editing shared weapon data.
//! The game sites are from the 1.0.2.1 image and Gamen0ut's weapon research:
//! https://github.com/ACDevkit/Kerosene/blob/main/research/weapons/NOTES.md

use std::sync::OnceLock;
use std::sync::atomic::{AtomicUsize, Ordering};

use vi_game::{hook, mem, native::Native, site, site::Site, world};

const WEAPON_SPREAD: Site = Site {
    name: "weapon base spread",
    rva: 0x00C9_19F0,
    bytes: &[
        0x56, 0x57, 0x48, 0x83, 0xEC, 0x78, 0xC5, 0xF8, 0x29, 0x74, 0x24, 0x60,
    ],
};
const RETICLE_BLOOM: Site = Site {
    name: "weapon bloom cap",
    rva: 0x00B1_D720,
    bytes: &[
        0x56, 0x57, 0x48, 0x83, 0xEC, 0x78, 0xC5, 0xF8, 0x29, 0x74, 0x24, 0x60,
    ],
};
const WEAPON_OWNER_LOOKUP: Site = Site {
    name: "weapon owner lookup",
    rva: 0x00C9_1AB0,
    bytes: &[
        0x56, 0x48, 0x83, 0xEC, 0x20, 0x31, 0xF6, 0x48, 0x85, 0xC9, 0x74, 0x1B, 0x48, 0x8B, 0x01,
        0xFF, 0x50, 0x58,
    ],
};
const DETOUR_BYTES: usize = 6;
const AIM_CAMERA: Native = Native {
    name: "IS_AIM_CAM_ACTIVE",
    rva: 0x03CD_4100,
    hash: 0x46F6_1F88_9670_BA90,
};
const AIM_SPREAD_SCALE: f32 = 0.45;
const WEAPON_OWNER: usize = 0x348;
const OWNER_PED_GETTER: usize = 0x58;

static IMAGE: OnceLock<(usize, usize)> = OnceLock::new();
static AIM_PED: AtomicUsize = AtomicUsize::new(0);
static SPREAD_ORIGINAL: AtomicUsize = AtomicUsize::new(0);
static BLOOM_ORIGINAL: AtomicUsize = AtomicUsize::new(0);

pub(super) fn install(base: usize) {
    if !std::env::var_os("JULIA_VODKA_AIM").is_some_and(|v| v == "1")
        || std::env::var_os("LARP_VI_MODE").is_some_and(|v| v != "story")
        || std::env::var_os("LARP_ONLINE_SERVER").is_some_and(|v| !v.is_empty())
    {
        return;
    }
    if ![
        WEAPON_SPREAD,
        RETICLE_BLOOM,
        WEAPON_OWNER_LOOKUP,
        world::FIND_PLAYER_PED,
    ]
    .iter()
    .all(|s| site::matches(base, s))
        || !AIM_CAMERA.ok(base)
    {
        tracing::warn!("VODKA aim: unsupported game code; the correction stays off");
        return;
    }
    for (entry, detour, original) in [
        (
            WEAPON_SPREAD,
            spread as *const () as usize,
            &SPREAD_ORIGINAL,
        ),
        (RETICLE_BLOOM, bloom as *const () as usize, &BLOOM_ORIGINAL),
    ] {
        if let Err(e) = redirect(
            base + entry.rva as usize,
            &entry.bytes[..DETOUR_BYTES],
            detour,
            original,
        ) {
            tracing::warn!(site = entry.name, e, "VODKA aim: the correction stays off");
            return;
        }
    }
    let _ = IMAGE.set(crate::cheats::image());
    tracing::info!("VODKA aim: local spread and reticle correction ready");
}

pub(super) fn update() {
    let Some(&(base, _)) = IMAGE.get() else {
        return;
    };
    let held = super::more::our_window() && super::more::key_down(b'Z' as i32);
    let ped = if held && !crate::page::Page::open() && AIM_CAMERA.call_ret(base, &mut [], 1)[0] != 0
    {
        world::player(base).unwrap_or(0)
    } else {
        0
    };
    AIM_PED.store(ped, Ordering::Release);
}

fn owned_by(weapon: usize, ped: usize) -> bool {
    let Some(&(base, size)) = IMAGE.get() else {
        return false;
    };
    let Some(owner) = mem::rd_u64(weapon + WEAPON_OWNER).filter(|&p| p != 0) else {
        return false;
    };
    let Some(vtable) = mem::rd_u64(owner as usize).filter(|&p| p != 0) else {
        return false;
    };
    let Some(get_ped) = mem::rd_u64(vtable as usize + OWNER_PED_GETTER) else {
        return false;
    };
    let address = get_ped as usize;
    if !(base..base.saturating_add(size)).contains(&address) {
        return false;
    }
    // SAFETY: this is the same owner virtual call the original spread getter
    // uses on its live weapon object; the function is in the checked image.
    let get_ped: extern "C" fn(u64) -> usize = unsafe { std::mem::transmute(address) };
    get_ped(owner) == ped
}

extern "C" fn spread(weapon: usize) -> f32 {
    // SAFETY: the matched function prologue is copied to the trampoline.
    let original: extern "C" fn(usize) -> f32 =
        unsafe { std::mem::transmute(SPREAD_ORIGINAL.load(Ordering::Acquire)) };
    let value = original(weapon);
    let ped = AIM_PED.load(Ordering::Acquire);
    adjusted(value, ped != 0 && owned_by(weapon, ped))
}

extern "C" fn bloom(weapon: usize) -> f32 {
    // SAFETY: the matched function prologue is copied to the trampoline.
    let original: extern "C" fn(usize) -> f32 =
        unsafe { std::mem::transmute(BLOOM_ORIGINAL.load(Ordering::Acquire)) };
    let value = original(weapon);
    let ped = AIM_PED.load(Ordering::Acquire);
    adjusted(value, ped != 0 && owned_by(weapon, ped))
}

fn adjusted(value: f32, active: bool) -> f32 {
    if active && value.is_finite() && value > 0.0 {
        value * AIM_SPREAD_SCALE
    } else {
        value
    }
}

fn redirect(
    address: usize,
    prologue: &[u8],
    detour: usize,
    original: &AtomicUsize,
) -> Result<(), &'static str> {
    let block = hook::alloc_near(address, 4096).ok_or("no trampoline space")?;
    let absolute_jump = [0xFF, 0x25, 0, 0, 0, 0]; // jmp [rip+0]
    let mut code = absolute_jump.to_vec();
    code.extend_from_slice(&detour.to_le_bytes());
    let trampoline = block + code.len();
    code.extend_from_slice(prologue);
    code.extend_from_slice(&absolute_jump);
    code.extend_from_slice(&(address + prologue.len()).to_le_bytes());
    // SAFETY: fresh executable storage; the prologue consists of whole,
    // position-independent instructions. The original is published first.
    unsafe { std::ptr::copy_nonoverlapping(code.as_ptr(), block as *mut u8, code.len()) };
    original.store(trampoline, Ordering::Release);
    // SAFETY: install validated the bytes and this stub reaches their copy.
    unsafe { hook::jump_to(address, prologue.len(), block, code.len()) }
}
