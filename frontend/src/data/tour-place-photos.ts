import type { LibraryPhoto } from "./photo-library";

/**
 * Destinations with only one or two fitting free photos (08/12/2026, Unsplash API search, each photo viewed and
 * credited in docs/design/image-credits.md). Too few for a gallery set (photo-library.ts), so they are used only by
 * the tour photo seed (scripts/seeds/destination-photos), never as a destination gallery.
 */
export const tourPlacePhotos: Record<string, LibraryPhoto[]> = {
  hagiang: [
    { id: "1685584280839-a51ba5a1908d", page: "Ei7mGIWFlt4", author: "Ryan Le",
      alt: "Bản làng giữa thung lũng, núi non trùng điệp" },
    { id: "1728613902676-1d8b4e10eee5", page: "t5zo38BEB9k", author: "Dang Cong",
      alt: "Dãy núi đá vôi trong sương sớm trên đèo Mã Pì Lèng" },
  ],
  caobang: [
    { id: "1697015556424-756b0f152f0c", page: "LZo6i_lTSbw", author: "Huy Nguyen",
      alt: "Ruộng lúa chín giữa núi đá vôi ở Trùng Khánh nhìn từ trên cao" },
    { id: "1676557060110-ff0a202c33bd", page: "gRu6x3dOpec", author: "Quang Nguyen Vinh",
      alt: "Guồng nước tre bên sông, phía sau là núi đá vôi" },
  ],
  condao: [
    { id: "1694748678433-251bff9628b4", page: "10y2kh3TPzc", author: "Akela Biker",
      alt: "Mái cong chùa Vân Sơn, phía xa là núi" },
    { id: "1574417462817-a4e1aa71cc78", page: "S24lMtNc7SM", author: "Tony Pham",
      alt: "Đoàn xe máy trên con đường ven biển" },
  ],
  muine: [
    { id: "1777500822241-9d90e64e77f3", page: "Gry5B9NmYRU", author: "Margo Evardson",
      alt: "Đồi cát đỏ dưới bầu trời mây trắng" },
    { id: "1602593046951-15df47929b58", page: "5PsU7ZefLec", author: "Melody Temple",
      alt: "Bình minh trên đồi cát" },
  ],
  phuyen: [
    { id: "1684087599987-7ba8b208a35c", page: "xIpxaWFVgPw", author: "Dong Pham",
      alt: "Mũi đất phủ cây xanh nhô ra biển" },
  ],
  quangbinh: [
    { id: "1698658989153-a60a73549b4a", page: "XW3p2QHqOjI", author: "pen_ash",
      alt: "Thuyền trên sông Son trước cửa động Phong Nha" },
    { id: "1784351469687-b3cb0aca505f", page: "AuA7CVNkc2s", author: "Dennis Vu",
      alt: "Thuyền neo trong lòng động Phong Nha" },
  ],
  lyson: [
    { id: "1570511298607-cb0653eb919f", page: "qJQaBMPulBw", author: "Abe Bee",
      alt: "Con đường ven vách đá phủ cỏ xanh nhìn ra biển" },
  ],
  quynhon: [
    { id: "1745215342972-179b409c6549", page: "-xwTQMQnwlA", author: "Hưng Nguyễn",
      alt: "Ghềnh đá ven biển nước xanh ngọc" },
  ],
  tayninh: [
    { id: "1770820727782-66b26d347e28", page: "px4wljPvJtI", author: "Hoang Dang Khoa",
      alt: "Tượng Phật vàng trên đỉnh núi Bà Đen" },
    { id: "1731052209437-5afd06bc0c9b", page: "qIn7qf2yeSk", author: "Vivu Vietnam",
      alt: "Tượng trên đỉnh núi Bà Đen giữa biển mây" },
  ],
  vungtau: [
    { id: "1669867399180-40275114b8c4", page: "-i_ScX32Io8", author: "Nhan Nguyen",
      alt: "Con đường ven biển nhìn từ trên cao" },
  ],
  camau: [
    { id: "1601106835242-df0921bad4f3", page: "bom1KiGtuR0", author: "Chanh Duong",
      alt: "Dòng sông và nhà ven sông ở Thới Bình nhìn từ trên cao" },
  ],
};
