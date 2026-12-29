use rusqlite::Connection;
use serde_json::{json, Value};
use std::{path::PathBuf, process::Command, sync::Mutex};
use tauri::Manager;

struct Lab {
    db: PathBuf,
    busy: Mutex<()>,
}
fn database(lab: &Lab) -> Result<Connection, String> {
    Connection::open(&lab.db).map_err(|e| e.to_string())
}
#[tauri::command]
fn settings(lab: tauri::State<Lab>, name: Option<String>) -> Result<String, String> {
    let db = database(&lab)?;
    if let Some(value) = name {
        let v = value.trim();
        if v.is_empty() || v.chars().count() > 48 {
            return Err("Nazwa powinna mieć od 1 do 48 znaków".into());
        }
        db.execute("UPDATE settings SET name=?1 WHERE id=1", [v])
            .map_err(|e| e.to_string())?;
    }
    db.query_row("SELECT name FROM settings WHERE id=1", [], |row| row.get(0))
        .map_err(|e| e.to_string())
}
#[tauri::command]
async fn host(lab: tauri::State<'_, Lab>) -> Result<Value, String> {
    let sys = sysinfo::System::new_all();
    let disks = sysinfo::Disks::new_with_refreshed_list();
    let free = disks
        .iter()
        .filter(|d| lab.db.starts_with(d.mount_point()))
        .max_by_key(|d| d.mount_point().as_os_str().len())
        .map(|d| d.available_space());
    let ready = Command::new("podman")
        .args(["image", "exists", "localhost/cloud-simulator:0.0.1"])
        .status()
        .is_ok_and(|s| s.success());
    let kvm = std::fs::OpenOptions::new()
        .read(true)
        .write(true)
        .open("/dev/kvm")
        .is_ok();
    Ok(
        json!({"arch":std::env::consts::ARCH,"cpu":sys.cpus().len(),"ram":sys.total_memory(),"free":free,"ready":ready,"kvm":kvm}),
    )
}
#[tauri::command]
async fn boot(_app: tauri::AppHandle, lab: tauri::State<'_, Lab>) -> Result<String, String> {
    let _guard = lab.busy.try_lock().map_err(|_| "Trwa uruchamianie")?;
    let out = Command::new("podman")
        .args([
            "run",
            "--rm",
            "--pull=never",
            "--network",
            "none",
            "--read-only",
            "--cap-drop",
            "all",
            "localhost/cloud-simulator:0.0.1",
        ])
        .output()
        .map_err(|e| e.to_string())?;
    let log = String::from_utf8_lossy(&out.stdout);
    #[cfg(debug_assertions)]
    if std::env::var("CLOUD_SMOKE").as_deref() == Ok("1") {
        eprintln!("VM stdout: {} {:?}", log, out.status);
    }
    if out.status.success() {
        if let Some(line) = log
            .lines()
            .find(|line| line.starts_with("CLOUD_READY Linux "))
        {
            #[cfg(debug_assertions)]
            if std::env::var("CLOUD_SMOKE").as_deref() == Ok("1") {
                _app.exit(0)
            }
            return Ok(line.to_owned());
        }
    }
    Err(format!("{} {}", log, String::from_utf8_lossy(&out.stderr)))
}
fn main() {
    tauri::Builder::default().setup(|app|{
        let dir=app.path().app_data_dir()?;
        std::fs::create_dir_all(&dir)?;
        let db=dir.join("cloud.db");
        Connection::open(&db)?.execute_batch("CREATE TABLE IF NOT EXISTS settings(id INTEGER PRIMARY KEY,name TEXT NOT NULL); INSERT OR IGNORE INTO settings VALUES(1,'Moje laboratorium');")?;
        app.manage(Lab{db,busy:Mutex::new(())});
        #[cfg(debug_assertions)]
        if std::env::var("CLOUD_SMOKE").as_deref()==Ok("1"){
            let win=app.get_webview_window("main").unwrap();
            std::thread::spawn(move || {
                std::thread::sleep(std::time::Duration::from_secs(3));
                win.eval(r#"const timer=setInterval(()=>{const b=document.querySelector(".hero button:enabled");if(b){clearInterval(timer);b.click()}},300)"#).unwrap();
            });
        }
        Ok(())
    }).invoke_handler(tauri::generate_handler![settings,host,boot]).run(tauri::generate_context!()).expect("desktop runtime");
}
