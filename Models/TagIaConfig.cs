using System.Data;

// Modelo que representa a configuração de IA para uma tag.
// Ele define se a inteligência está ativa para a tag de um cliente e registra
// a data da configuração.
public class TagIaConfig
{
    public int Id {get; set;}

    // Identificador do cliente proprietário da tag.
    public string ClienteId {get; set;} = "";

    // Nome da tag configurada.
    public string TagName {get; set;} = "";

    // Indica se a IA está ativa para esta tag.
    public bool IaAtiva {get; set;} = true;

    // BACKLOG 43 (A5): avalia a tag só com os detectores de evidência
    // independente (valor congelado, faixa válida, estado, contador de vida),
    // sem os 6 da média. Padrão false (comportamento de sempre). Só vale com
    // alguma chave de regra ligada para o cliente. Cadastrada pelo
    // "cadastrar-regras"; fora do JSON da API para manter o contrato HTTP
    // (a API de cadastro das regras está no BACKLOG).
    [System.Text.Json.Serialization.JsonIgnore]
    public bool SomenteEvidenciaIndependente {get; set;}

    // Data e hora em que a configuração foi salva.
    public DateTime DataConfiguracao {get; set;} = DateTime.Now;
}