using Etiqueta.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Etiqueta.Infraestructura;

// Valores con los que arranca la planta: los de la hoja y los del prototipo. Después los cambia calidad en
// administración. Se siembran solo en las listas vacías, así que nunca pisan lo que ya se cambió.
public static class CatalogosIniciales
{
    public sealed record Valor(string Texto, string Pt, string En, string Ko, string Fr);

    public static readonly IReadOnlyDictionary<ListaCatalogo, Valor[]> Valores = new Dictionary<ListaCatalogo, Valor[]>
    {
        [ListaCatalogo.ProblemasSoldadura] =
        [
            new("proyección de soldadura", "respingo de solda", "weld spatter", "용접 스패터", "projection de soudure"),
            new("deformación de chapa", "deformação de chapa", "panel deformation", "판금 변형", "déformation de tôle"),
            new("pestaña deformada", "aba deformada", "deformed flange", "플랜지 변형", "bord tombé déformé"),
            new("punto de soldadura faltante", "ponto de solda faltando", "missing weld spot", "용접점 누락", "point de soudure manquant"),
            new("desbordamiento de mástico", "excesso de mástique", "sealer overflow", "실러 넘침", "débordement de mastic"),
            new("la pieza llegó dañada", "a peça chegou danificada", "part arrived damaged", "부품 입고 시 손상", "pièce arrivée abîmée"),
            new("otro: avisar al supervisor", "outro: avisar o supervisor", "other: tell the supervisor", "기타: 감독자에게 알림", "autre : prévenir le superviseur"),
        ],
        [ListaCatalogo.ProblemasPintura] =
        [
            new("depósito de partículas", "depósito de partículas", "dirt inclusion", "이물 부착", "grain de poussière"),
            new("falta de pintura", "falta de tinta", "missing paint", "도장 누락", "manque de peinture"),
            new("chorreado", "escorrimento", "paint run", "흘러내림", "coulure"),
            new("rayón", "risco", "scratch", "긁힘", "rayure"),
            new("diferencia de tono", "diferença de tonalidade", "shade difference", "색상 차이", "écart de teinte"),
            new("otro: avisar al supervisor", "outro: avisar o supervisor", "other: tell the supervisor", "기타: 감독자에게 알림", "autre : prévenir le superviseur"),
        ],
        [ListaCatalogo.ProblemasEnsamble] =
        [
            new("falta la pieza", "falta a peça", "part missing", "부품 누락", "pièce manquante"),
            new("mal montado", "mal montado", "badly fitted", "조립 불량", "mal monté"),
            new("no funciona", "não funciona", "does not work", "작동 안 함", "ne fonctionne pas"),
            new("rayón o golpe", "risco ou batida", "scratch or dent", "긁힘 또는 찍힘", "rayure ou choc"),
            new("ruido", "ruído", "noise", "소음", "bruit"),
            new("otro: avisar al supervisor", "outro: avisar o supervisor", "other: tell the supervisor", "기타: 감독자에게 알림", "autre : prévenir le superviseur"),
        ],
        [ListaCatalogo.ProblemasMadc] =
        [
            new("falta la pieza", "falta a peça", "part missing", "부품 누락", "pièce manquante"),
            new("mal montado", "mal montado", "badly fitted", "조립 불량", "mal monté"),
            new("no funciona", "não funciona", "does not work", "작동 안 함", "ne fonctionne pas"),
            new("rayón o golpe", "risco ou batida", "scratch or dent", "긁힘 또는 찍힘", "rayure ou choc"),
            new("ruido", "ruído", "noise", "소음", "bruit"),
            new("otro: avisar al supervisor", "outro: avisar o supervisor", "other: tell the supervisor", "기타: 감독자에게 알림", "autre : prévenir le superviseur"),
        ],
        [ListaCatalogo.AnomaliasPista] =
        [
            new("ruido", "ruído", "noise", "소음", "bruit"),
            new("vibración", "vibração", "vibration", "진동", "vibration"),
            new("dirección", "direção", "steering", "조향", "direction"),
            new("frenos", "freios", "brakes", "브레이크", "freins"),
            new("otro", "outro", "other", "기타", "autre"),
        ],
        [ListaCatalogo.AnomaliasGuaje] =
        [
            new("fuga de líquido", "vazamento de fluido", "fluid leak", "액 누유", "fuite de liquide"),
            new("cableado o tubería suelta", "chicote ou tubulação solta", "loose wiring or pipe", "배선 또는 배관 풀림", "faisceau ou tuyau desserré"),
            new("golpe o daño bajo el piso", "batida ou dano sob o assoalho", "impact or damage under the floor", "하부 충격 또는 손상", "choc ou dégât sous caisse"),
            new("tornillo faltante o sin apriete", "parafuso faltando ou sem aperto", "missing or loose bolt", "볼트 누락 또는 조임 불량", "vis manquante ou non serrée"),
            new("protección bajo piso dañada", "proteção sob o assoalho danificada", "damaged underbody protection", "하부 보호재 손상", "protection sous caisse abîmée"),
            new("otro", "outro", "other", "기타", "autre"),
        ],
        [ListaCatalogo.AnomaliasPesd] =
        [
            new("desviación en la evaluación estática", "desvio na avaliação estática", "deviation in the static evaluation", "정적 평가 편차", "écart à l'évaluation statique"),
            new("desviación en la evaluación dinámica", "desvio na avaliação dinâmica", "deviation in the dynamic evaluation", "동적 평가 편차", "écart à l'évaluation dynamique"),
            new("otro", "outro", "other", "기타", "autre"),
        ],
        [ListaCatalogo.PlanesVigilancia] =
        [
            new("PV-12 · torque de la rueda trasera derecha", "PV-12 · torque da roda traseira direita", "PV-12 · rear right wheel torque", "PV-12 · 우측 뒷바퀴 토크", "PV-12 · couple de serrage de la roue arrière droite"),
            new("PV-15 · sello de la puerta trasera izquierda", "PV-15 · vedação da porta traseira esquerda", "PV-15 · rear left door seal", "PV-15 · 좌측 뒷문 실링", "PV-15 · joint de la porte arrière gauche"),
            new("PV-18 · conector del sensor ABS delantero", "PV-18 · conector do sensor ABS dianteiro", "PV-18 · front ABS sensor connector", "PV-18 · 앞 ABS 센서 커넥터", "PV-18 · connecteur du capteur ABS avant"),
        ],
        [ListaCatalogo.ChequeoEntrega] =
        [
            new("batería totalmente cargada y bornes apretados", "bateria totalmente carregada e bornes apertados", "battery fully charged and terminals tight", "배터리 완충 및 단자 조임", "batterie entièrement chargée et bornes serrées"),
            new("presencia de las 2 llaves", "presença das 2 chaves", "both keys present", "열쇠 2개 확인", "présence des 2 clés"),
            new("encendedor, radio y documentos de bordo", "acendedor, rádio e documentos de bordo", "lighter, radio and on-board documents", "시거잭, 라디오, 차량 서류", "allume-cigare, radio et documents de bord"),
            new("aspecto general sin manchas, rayas ni golpes", "aspecto geral sem manchas, riscos nem batidas", "overall appearance with no stains, scratches or dents", "얼룩, 긁힘, 찍힘 없는 전체 외관", "aspect général sans taches, rayures ni chocs"),
        ],
        [ListaCatalogo.PiezasIntervenidas] =
        [
            new("conector", "conector", "connector", "커넥터", "connecteur"),
            new("tornillería", "parafusos", "fasteners", "체결 부품", "visserie"),
            new("faro", "farol", "headlamp", "전조등", "projecteur"),
            new("cableado", "chicote", "harness", "배선", "faisceau"),
            new("guarnecido", "forração", "trim", "내장재", "garniture"),
            new("racor", "conexão", "fitting", "피팅", "raccord"),
            new("otra", "outra", "other", "기타", "autre"),
        ],
    };

    public static async Task SembrarAsync(ContextoEtiqueta db, CancellationToken cancelar = default)
    {
        var conValores = await db.ValoresCatalogo.Select(v => v.Lista).Distinct().ToListAsync(cancelar);
        foreach (var (lista, valores) in Valores)
        {
            if (conValores.Contains(lista)) continue;
            db.ValoresCatalogo.AddRange(valores.Select((v, i) => new ValorCatalogo
            {
                Id = Guid.CreateVersion7(), Lista = lista, Texto = v.Texto, Pt = v.Pt, En = v.En, Ko = v.Ko, Fr = v.Fr, Orden = i + 1, Activo = true,
            }));
        }
        await CompletarTraduccionesAsync(db, cancelar);
        await db.SaveChangesAsync(cancelar);
    }

    // Cuando llega un idioma nuevo, los valores que ya estaban en la base no lo tienen. Se completa solo lo que
    // falta y solo en los valores de arranque: una traducción que calidad ya escribió no se toca.
    private static async Task CompletarTraduccionesAsync(ContextoEtiqueta db, CancellationToken cancelar)
    {
        var sinFrances = await db.ValoresCatalogo.Where(v => v.Fr == null).ToListAsync(cancelar);
        foreach (var v in sinFrances)
        {
            var inicial = Valores.GetValueOrDefault(v.Lista)?.FirstOrDefault(x => x.Texto == v.Texto);
            if (inicial is not null) v.Fr = inicial.Fr;
        }
    }
}
