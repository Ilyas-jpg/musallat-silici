// Açılış ekranı programın yan şeridi gibi davranır: film ilerledikçe zemin ve durum yazısı programdaki gibi değişir.
const acilis = document.querySelector(".acilis");
const film = acilis.querySelector("video");
const yazi = acilis.querySelector(".hal");
const dugme = acilis.querySelector(".oynat");

const HALLER = [
  [0, "mavi", "Tarama hiçbir dosyayı değiştirmez. Temizlemeden önce size sorulur."],
  [3.5, "kirmizi", "Virüs bulundu. Tarama bitene kadar belleği çıkarmayın."],
  [5.4, "kirmizi", "Virüs bulundu. Temizlenmeden bu belleği başka bilgisayara takmayın."],
  [10.0, "yesil", "Temizlendi ve yeniden taranarak doğrulandı."],
];

function uygula() {
  const [, hal, metin] = HALLER.findLast(([an]) => film.currentTime >= an);
  if (acilis.dataset.hal !== hal) acilis.dataset.hal = hal;
  if (yazi.textContent !== metin) yazi.textContent = metin;
}

function izle() {
  uygula();
  if (!film.paused) requestAnimationFrame(izle);
}

film.addEventListener("play", () => {
  dugme.textContent = "Durdur";
  izle();
});
film.addEventListener("pause", () => (dugme.textContent = "Oynat"));
dugme.addEventListener("click", () => (film.paused ? film.play() : film.pause()));
dugme.hidden = false;

// Hareketi azaltmak isteyenlerde film kendiliğinden oynamaz; düğmeyle başlatılabilir.
if (matchMedia("(prefers-reduced-motion: reduce)").matches) dugme.textContent = "Oynat";
else film.play().catch(() => (dugme.textContent = "Oynat"));
