# Guia de configuração do RCynQ

[English](../En/SetupGuide.md) · [Deutsch](../De/SetupGuide.md) · [Español](../Es/SetupGuide.md) · [Français](../Fr/SetupGuide.md) · **Português** · [Русский](../Ru/SetupGuide.md)

Participam três computadores:

| Nó | Computador |
|---|---|
| **Workstation** | onde edita o projeto |
| **Origin** | onde estão os repositórios privados |
| **Relay** | um que os outros dois conseguem alcançar |

Siga os passos por ordem. Quando um passo tem variantes, escolha a que se adequa ao computador.

## 1. Verificar quem alcança quem

| De | Para | Porta |
|---|---|---|
| Workstation | Relay | 22 |
| Origin | Relay | 22 |
| Relay | Origin | 22 (variante A do passo 3) ou 18444 (variante B) |
| Relay | Workstation | 22 (variante A) ou 18444 (variante B) |

A forma como os computadores se alcançam (rede local, qualquer VPN, endereço público) fica ao seu critério; o RCynQ só precisa de que os endereços respondam. Anote o endereço de cada computador tal como o vizinho o vê.

**Sem Relay.** Se a Workstation e o Origin se alcançam diretamente, salte o passo 4 e todas as menções ao Relay.

## 2. Instalar

Em cada computador, uma das opções:

| Sistema | Pacote | Onde ficam as definições e os dados |
|---|---|---|
| Windows | `RCynQ-<version>-setup.exe`, **instalar só para mim** (a opção predefinida): em `%LOCALAPPDATA%\Programs\RCynQ`, sem direitos de administrador | `config` e `data` dentro da instalação |
| Windows | `RCynQ-<version>-setup.exe`, **instalar para todos os utilizadores**: em `Program Files`, o Windows pede direitos de administrador | `%APPDATA%\RCynQ` e `%LOCALAPPDATA%\RCynQ` de cada utilizador |
| Windows | `RCynQ-<version>-win-x64.zip`: descompacte para uma pasta onde possa escrever, por exemplo `C:\RCynQ`, não para `Program Files` | `config` e `data` junto ao programa |
| Debian, Ubuntu | `RCynQ-<version>-linux-x64.deb`: `sudo apt install ./RCynQ-<version>-linux-x64.deb`; o Git e o cliente SSH são instalados com ele | `~/.config/RCynQ` e `~/.local/share/RCynQ` de cada utilizador |
| Linux, macOS | `RCynQ-<version>-<platform>.tar.gz`: descompacte para uma pasta onde possa escrever, por exemplo `~/rcynq` | `config` e `data` junto ao programa |

Depois inicie o RCynQ: a partir do menu Iniciar ou `RCynQ.exe` (Windows), do menu de aplicações ou `rcynq-ui` (`.deb`),
`./RCynQ.sh` (arquivos para Linux e macOS). O `README.txt` do pacote diz o mesmo para o seu sistema.

Na Workstation e no Origin, instale o Git e verifique-o: `git --version`.

Use um pacote limpo para cada computador. Não copie uma pasta onde o RCynQ já foi executado: as suas pastas `config` e `data` são a identidade desse nó.

**Versões novas.** Alguns segundos depois do arranque e depois uma vez por dia, o RCynQ lê a lista de versões publicadas no seu site. Quando sai uma versão mais recente, um aviso na janela oferece **Abrir o site** (as transferências do projeto) ou **Não lembrar esta versão**; uma versão posterior volta a ser oferecida. A cruz à direita fecha o aviso até ao próximo arranque. Nada é transferido nem instalado sozinho, e nada sobre si ou os seus nós é enviado. **Definições → Atualizações** mostra o resultado da última verificação, verifica a pedido e desliga as verificações.

## 3. Escolher como o nó aceita ligações

O Relay usa sempre a variante A. Para a Workstation e o Origin, escolha em cada computador.

### Variante A — servidor SSH

O mais rápido: **Papel e nós → Exportar a configuração → Instalar o servidor SSH** (ou `rcynq ssh install-server`) e confirmar o pedido de administrador. O RCynQ instala, inicia e abre o servidor sozinho; se não for possível, mostra os comandos para executar à mão. Os comandos abaixo fazem o mesmo à mão.

**Windows** (PowerShell como administrador):

```powershell
Add-WindowsCapability -Online -Name OpenSSH.Server~~~~0.0.1.0
Set-Service -Name sshd -StartupType Automatic
Start-Service sshd
```

Se o primeiro comando falhar com `0x800f0954`, instale `OpenSSH-Win64-*.msi` das [versões do Win32-OpenSSH](https://github.com/PowerShell/Win32-OpenSSH/releases) com `msiexec /i <ficheiro> ADDLOCAL=Server`, inicie o serviço como acima e abra a porta:

```powershell
New-NetFirewallRule -Name sshd -DisplayName 'OpenSSH Server (sshd)' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 22
```

**Linux:**

```bash
sudo apt install openssh-server      # ou: sudo dnf install openssh-server
sudo systemctl enable --now ssh      # no Fedora e no RHEL o serviço chama-se sshd
```

**macOS:** Definições do Sistema → Geral → Partilha → Início de sessão remoto.

Verifique: `ssh -V` mostra uma versão e o serviço está em execução (`Get-Service sshd` / `systemctl status ssh`).

### Variante B — porta TLS própria, sem servidor SSH

Para um computador onde não é possível instalar um servidor SSH. Abra a porta TCP de entrada `18444`.

O mais rápido: **Papel e nós → Exportar a configuração → Abrir a porta 18444 na firewall** (ou `rcynq endpoint open-port`) e confirmar o pedido de administrador. À mão:

**Windows** (PowerShell como administrador):

```powershell
New-NetFirewallRule -Name rcynq -DisplayName 'RCynQ' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 18444
```

**Linux:** `sudo ufw allow 18444/tcp` ou `sudo firewall-cmd --permanent --add-port=18444/tcp && sudo firewall-cmd --reload`.

O *cliente* SSH continua a ser necessário neste computador quando é usado um Relay: `ssh -V`.

## O mais rápido: convites

Faça os passos 1–3 e defina o papel de cada computador na janela de configuração. Depois, duas linhas de texto configuram toda a cadeia.

Depois da primeira configuração, o assistente **Ligar um nó** abre-se sozinho; mais tarde está em **Papel e nós → Ligar um nó**. Verifica se o computador aceita vizinhos, propõe instalar o servidor SSH se não aceitar e desenha a cadeia enquanto trabalha.

1. No Relay: no assistente **Seguinte**, depois **Criar o convite** para o **Origin**, e copie-o.
2. No Origin: **Através de um Relay → Seguinte → Tenho um convite**, cole-o, **Juntar-se**. Depois o assistente propõe **Convidar um nó**: crie o convite para a Workstation e copie-o.
3. Na Workstation: **Através de um Relay → Seguinte → Tenho um convite**, cole-o, **Juntar-se**.

Sem Relay escolha **Diretamente**: o Origin convida e a Workstation junta-se com o convite dele. Cada etapa da adesão é mostrada com o seu resultado; depois continue no passo 9.

Se o Relay tiver de permitir um nó com direitos de administrador, confirme o pedido no Relay: a adesão aguarda até três minutos e depois continua sozinha.

Um convite é um segredo: quem o tiver pode juntar-se uma vez até expirar (1 hora, 24 horas ou 7 dias). Passe-o em privado. Leva o token de ligação, por isso nada tem de ser copiado à mão. Linha de comandos: `rcynq invite --role Workstation`, `rcynq join <convite>`, `rcynq invitation list`, `rcynq invitation revoke <id>`.

Os passos 4–8 abaixo são a mesma configuração com ficheiros, para quando não for possível usar um convite.

## 4. Configurar o Relay

1. Inicie o RCynQ. Na janela de configuração indique o identificador do nó (por exemplo `relay-1`), o papel **Relay**, e guarde.
2. **Papel e nós → Exportar a configuração.** Todos os endereços do computador vão no ficheiro; escreva também um nome de anfitrião se o Relay for alcançado por um nome ou atrás de NAT. Exporte `relay.rcynq.json`. Os dois extremos importam este único ficheiro e cada um usa o endereço que lhe responde.

## 5. Configurar o Origin

1. Inicie o RCynQ. Na janela de configuração indique:
   - o identificador do nó, por exemplo `origin-1`;
   - o papel **Origin**;
   - a pasta do repositório Git (a que contém `.git`);
   - **Como os vizinhos se ligam a este nó** — *Através do servidor SSH deste computador* (variante A) ou *Sem servidor SSH: porta própria com TLS* (variante B).
2. Copie o **token de ligação partilhado** gerado. A Workstation precisa do mesmo.
3. Guarde.
4. **Papel e nós → Exportar a configuração.** A chave é criada sozinha se o computador não tiver nenhuma. Exporte `origin.rcynq.json`.

O repositório tem o nome da sua pasta. É esse o nome que a Workstation vai ver.

## 6. Configurar a Workstation

1. Inicie o RCynQ. Na janela de configuração indique:
   - o identificador do nó, por exemplo `workstation-1`;
   - o papel **Workstation**;
   - uma pasta para a cópia de trabalho. Uma pasta vazia serve: o primeiro Pull preenche-a;
   - o **token de ligação partilhado** copiado do Origin;
   - **Como os vizinhos se ligam a este nó** — variante A ou B como no passo 3.
2. Guarde.
3. **Papel e nós → Exportar a configuração.** Exporte `workstation.rcynq.json`.

## 7. Trocar os ficheiros dos nós

Em cada computador: **Papel e nós → Importar uma configuração**, por qualquer ordem. Depois de cada importação o RCynQ faz a verificação e diz se a ligação funciona.

| Em | Importar |
|---|---|
| Workstation | `relay.rcynq.json` e `origin.rcynq.json` |
| Origin | `relay.rcynq.json` e `workstation.rcynq.json` |
| Relay | `workstation.rcynq.json` e `origin.rcynq.json` |

Sem Relay: a Workstation importa `origin.rcynq.json` e o Origin importa `workstation.rcynq.json`.

Os ficheiros não contêm chaves privadas. Passe-os por um canal de confiança.

## 8. Permitir as ligações

Depois de cada importação, o RCynQ propõe permitir a chave do vizinho.

- **Variante A:** confirme. No Windows confirme também o pedido de administrador. A chave só pode reencaminhar portas ao longo da cadeia e não pode executar comandos.
- **Variante B:** não há nada a fazer; não há servidor SSH para configurar.

Se recusou, prima **Papel e nós → Permitir ligações de nós**.

## 9. Verificar e fazer Pull

1. Na Workstation e no Origin: **Diagnóstico → Executar verificação**. Corrija o que estiver a vermelho; cada verificação falhada diz como.
2. Na Workstation: **Ramos → Pull a partir do Origin**. A pasta contém agora o projeto.
3. Edite um ficheiro, abra **Sincronização** e prima **Enviar alterações**. O ficheiro aparece no Origin.

A partir de agora: **Pull** para obter commits novos, **Enviar alterações** para entregar as suas edições. As alterações feitas no Origin são enviadas de lá da mesma forma.

**Ver antes de enviar.** Um duplo clique num ficheiro alterado mostra as suas alterações face à versão que o outro nó tem: o Origin numa Workstation, a Workstation num Origin. Para enviar só uma parte das alterações de um ficheiro, escolha-as: na janela **Alterações em …** marque as alterações que vão, ou use **Escolher alterações** no menu do ficheiro. Esse ficheiro fica marcado como **só o escolhido** e só vão as alterações escolhidas; o resto fica e vai num patch posterior. **Escolher todas as alterações** no mesmo menu desfaz a escolha. Com as caixas de seleção ativas, a caixa de um ficheiro acompanha as suas alterações: a janela de um ficheiro excluído abre sem nenhuma alteração marcada, marcar uma volta a incluir o ficheiro e desmarcar todas deixa-o de fora. Um duplo clique só abre a janela e deixa a caixa como estava. Enquanto o RCynQ trabalha num ficheiro (a sua janela de alterações, uma ferramenta de fusão, uma reversão), a sua linha mostra um anel a girar e as ações que alteram o ficheiro esperam até o trabalho terminar. Uma escolha feita sobre uma versão que o outro nó já não tem (depois de um Pull ou de um patch recebido) é reposta, e o RCynQ avisa. **Definições → Ver as alterações** mostra as alterações na ferramenta de fusão: aí a versão do outro nó fica à esquerda, e as alterações que não devem ir são anuladas no painel direito antes de guardar e fechar a ferramenta. Guardar um ficheiro patch e `rcynq patch send` seguem a mesma escolha.

**Reverter um ficheiro.** Numa Workstation cuja árvore de trabalho é um repositório Git, **Reverter todas as alterações** no fundo do menu de um ficheiro reverte, depois de um aviso, as suas alterações na árvore de trabalho: o ficheiro é reposto a partir do índice do Git, por isso as alterações preparadas para commit ficam, e um ficheiro novo que o Git não segue é eliminado. Isto não pode ser desfeito. Um Origin não o oferece: o seu repositório só muda com patches.

**Mudar de ramo.** Numa Workstation, **Ramos → Mudar para** lista todos os ramos locais e todos os ramos obtidos do Origin; escrever parte de um nome reduz a lista, e Enter escolhe a primeira correspondência. O botão de filtro junto à pesquisa restringe-a pelo estado: **Presença** (obtido, isto é, neste computador, ou não obtido) e **Localização** (no Origin ou só local); uma marca aplica-se de imediato, uma secção sem nada marcado não restringe a lista e **Repor** retira o filtro. A cor e a nota junto ao nome dizem o seu estado: verde, obtido do Origin (aqui e no Origin, com `↑`/`↓` quando os dois diferem); azul, no Origin e ainda não obtido (escolhê-lo cria o ramo local, que segue o Origin); cinzento, só neste computador. Só este computador muda: o Origin fica no seu ramo, e um aviso sob o ramo atual indica quando o Origin tem outro ramo ativo, porque as alterações que enviar vão para lá. Quando a árvore de trabalho tem alterações, o RCynQ pergunta: **Levar as alterações** (o Git recusa se colidirem com o outro ramo, e nada muda) ou **Guardar num patch e mudar** (as alterações vão primeiro para um ficheiro `.patch` à sua escolha; logo após a mudança o RCynQ propõe restaurá-las a partir desse ficheiro, e se não encaixarem nos ficheiros do novo ramo, o Git recusa, nada muda e o ficheiro fica para **Aplicar patch**, inteiro ou em parte). Nada é deitado fora: os commits que o Origin não tem ficam no seu ramo, e não se abandona um HEAD destacado cujos commits não estão em nenhum ramo. Linha de comandos: `rcynq git branches`, `rcynq git switch <ramo> [--carry | --save-patch <ficheiro> [--force]]`.

## 10. Mais repositórios

1. No Origin: **Ramos → Adicionar um repositório** e escolha a pasta de outro repositório Git.
2. Em qualquer dos nós escolha o repositório na lista no topo da janela. O nó muda sem reiniciar.
3. Na Workstation, um repositório que ainda não está no computador pede uma pasta e depois obtém-se sozinho.
4. O outro nó mostra um aviso: **Mudar também** ou **Ficar**. As alterações só são trocadas enquanto ambos os nós trabalham com o mesmo repositório.

Linha de comandos: `rcynq repo list`, `rcynq repo add <name> <path>`, `rcynq repo use <name>`, `rcynq repo remove <name>`.

Remover um repositório da lista nunca elimina a sua pasta nem os seus ficheiros.

## 11. Rotas de reserva e vários Relay

Quando já existe na cadeia um nó desse papel, uma importação não altera nada em silêncio: pergunta o que é o ficheiro.

| O que é importado | Opções |
|---|---|
| O mesmo nó noutro endereço | **Outra rota para o mesmo nó** — o endereço é adicionado às rotas do nó. **Substituição** — o novo endereço ocupa o lugar do que está em uso |
| Outro Relay | **Mais um nó** — o Relay entra na cadeia antes da extremidade. **Substituição** — ocupa o lugar do Relay escolhido |
| Outra extremidade | Apenas **Substituição**: uma cadeia termina num nó |

Um nó substituído é esquecido juntamente com as suas chaves. Depois de uma substituição prima **Permitir ligações de nós**, para que a sua chave perca o acesso.

**Uma rota de reserva.** Exemplo: dois computadores estão ligados por um túnel AmneziaWG sobre UDP e, ao lado, funciona um túnel sobre TCP.

1. No vizinho exporte novamente a configuração, escolhendo o endereço do segundo túnel.
2. Importe o ficheiro e escolha **Outra rota para o mesmo nó**.
3. Por baixo do nó, em **Nós da cadeia**, aparecem as suas rotas com o estado e a latência.

A **escolha automática** está ativa por omissão: é usada a rota preferida que responde e, entre iguais, a mais rápida. Quando uma rota deixa de responder, o tráfego passa para a seguinte; quando a melhor volta a responder, o nó regressa a ela. As setas mudam a prioridade (a mais baixa é a preferida). A marca junto a uma rota fixa-a manualmente até voltar à escolha automática.

Se o caminho passar por um Relay, importe lá também o segundo endereço: um Relay só reencaminha para endereços que conhece.

**Uma cadeia de dois Relay** (`Workstation → Relay 1 → Relay 2 → Origin`).

1. Na Workstation e no Origin importe ambos os Relay; para o segundo escolha **Mais um nó**. A ordem é a ordem de importação, contada a partir deste nó.
2. Em cada Relay importe o Relay vizinho e ambas as extremidades.
3. Em cada nó prima **Permitir ligações de nós**.

Linha de comandos: `rcynq import <file> --as route|replace|hop [--link <link>]`. Sem `--as`, uma importação destas não altera nada e lista as opções.

No `syncbridge.json`, os endereços de reserva de uma ligação estão em `Routes` (`Host`, `Name` opcional, `SshPort`, `SshUser`, `Priority`); a prioridade do endereço da própria ligação é `RoutePriority`.

## 12. Commits preparados na Workstation

Quando um ramo é preparado na Workstation (cherry-picks, fusões para uma versão), os seus commits podem chegar ao Origin tal como estão: os mesmos hashes, autores e ordem, no ramo local do Origin e prontos para fazer push a partir daí. O próprio RCynQ nunca faz push.

1. No Origin: **Definições → Commits da Workstation → Aceitar commits da Workstation**. Está desligado por omissão; enquanto estiver desligado, o Origin recusa commits.
2. Na Workstation, o ramo tem de existir no Origin e partir diretamente do seu último commit: faça primeiro um **Pull**.
3. **Sincronização → Commits por enviar** lista os commits que o Origin não tem, os mais recentes em cima. Marque o mais recente a enviar; todos os mais antigos ficam marcados com ele.
4. Prima **Enviar commits**. O Origin avança o mesmo ramo e a lista fica vazia.

Se a árvore de trabalho do Origin tiver alterações, os commits esperam lá: trate das alterações (guarde-as com stash ou descarte-as) e prima **Aplicar** no Origin, ou **Recusar**. Até lá, o Origin recusa patches de ficheiros. Commits feitos sobre outro commit, ou para outro ramo que não o ativo no Origin, são recusados de imediato.

**Anular commits** anula os commits por enviar mais recentes, como `git reset`: Soft mantém as alterações no índice, Mixed na árvore de trabalho, Hard descarta-as. Só funciona quando a árvore de trabalho não tem alterações.

Linha de comandos: `rcynq commits list`, `rcynq commits send [--up-to <hash>]`, `rcynq commits reset --to <hash> --mode Soft|Mixed|Hard`, no Origin `rcynq commits apply <id>` e `rcynq commits decline <id>`. No `syncbridge.json`, o interruptor chama-se `AcceptCommits`.

## 13. Ficheiros de patch

As alterações não têm de ser enviadas logo. Um ficheiro `.patch` comum guarda-as para mais tarde, na Workstation e no Origin.

1. **Sincronização → Guardar patch** escreve todos os ficheiros alterados num ficheiro de patch, ou só os marcados no modo de seleção. O `git apply` também entende esse ficheiro.
2. Com **Manter as alterações no ramo de trabalho** desligado, as alterações guardadas saem da árvore de trabalho assim que o ficheiro é escrito.
3. **Ramos → Aplicar patch** traz um patch de volta: escolha os ficheiros numa lista simples ou numa árvore e prima **Aplicar**. Nada vai para o índice nem para um commit: o resultado aparece como alterações locais comuns.

Um patch encaixa por inteiro ou não muda nada, e o RCynQ diz porquê. Um ficheiro de patch não chega sozinho ao outro nó: aplique-o e envie as alterações como habitualmente.

Linha de comandos: `rcynq patch save <file> [--path <file>]... [--discard] [--force]`, `rcynq patch files <file>`, `rcynq patch apply <file> [--path <file>]...`.

## 14. Conflitos e ferramenta de fusão

Quando um patch recebido encontra alterações locais nos mesmos ficheiros, o RCynQ mostra-os ficheiro a ficheiro e pergunta o que fazer: **Manter as alterações locais**, **Aplicar o recebido por cima do local** (é feita uma cópia de segurança dos ficheiros substituídos), **Usar o Git** (uma fusão a três vias) ou resolver o conflito numa ferramenta de fusão.

1. **Definições → Ferramenta de fusão** escolhe a ferramenta: o RCynQ encontra as conhecidas no computador, e **Outra ferramenta…** descreve qualquer outra pelo seu programa e argumentos.
2. Na janela do conflito escolha resolver na ferramenta. As alterações em sítios diferentes fundem-se sozinhas; os ficheiros cujas edições colidem abrem-se um a um. Funda o ficheiro, guarde-o e feche a ferramenta.

Nada é escrito até todos os ficheiros estarem fundidos.

Linha de comandos: `rcynq patch list`, `rcynq patch resolve <id> --policy KeepLocal|ApplyIncomingOverLocal|UseGit`; uma ferramenta de fusão só se usa a partir da aplicação.

## 15. Fechar a janela, mudar o papel, recomeçar

**Fechar a janela.** No Windows e no macOS, fechar a janela apenas a oculta: o nó continua a funcionar, e o ícone do RCynQ na área de notificação (na barra de menus no macOS) devolve a janela. **Sair** no menu do ícone termina o RCynQ juntamente com o seu serviço. Voltar a iniciar o RCynQ enquanto está a funcionar mostra a mesma janela. **Definições → Janela** desliga isto. No Linux está desligado até o ligar: o ícone só aparece num ambiente de trabalho que mostre ícones da bandeja (no GNOME, com a extensão AppIndicator).

**Mudar o papel.** **Papel e nós → Papel do nó** muda o papel e o caminho do nó; o serviço reinicia com eles. Com dois ou mais perfis de Workstation o papel não pode mudar: elimine primeiro os perfis a mais.

**Recomeçar.** **Definições → Zona de perigo → Eliminar dados do nó…** elimina a configuração, as chaves, a base de dados, os patches, o histórico e os registos do nó, e as suas linhas no `authorized_keys`, assim que escrever o identificador do nó. Os repositórios, as definições da aplicação, o servidor SSH e a regra da firewall mantêm-se. Depois abre-se a configuração inicial, onde se pode escolher qualquer papel. Os vizinhos continuam a conhecer o nó antigo: remova lá a sua ligação e volte a ligar.

Linha de comandos, com o RCynQ fechado: `rcynq node reset`. Mostra o que é eliminado e o que se mantém, e pede o identificador do nó; `--confirm <node-id>` dá-o antecipadamente, para scripts.

## 16. Vários trabalhos: perfis de Workstation

Uma Workstation pode trabalhar para vários trabalhos, cada um com o seu Origin. Os cartões no topo de **Resumo** são os perfis; o ativo tem o contorno da sua cor.

- **Novo perfil:** o cartão **+**. Dê-lhe um nome e uma cor. O RCynQ muda para ele e abre a configuração inicial: o papel continua Workstation, e o identificador de nó proposto termina com o identificador do perfil, para que os Origin distingam os perfis. Depois ligue-o como nas secções 3–6 ou com um convite. Até a configuração terminar, o botão em cima à esquerda volta ao perfil anterior.
- **Mudar:** clique num cartão. O RCynQ espera que termine um envio, uma receção ou um Pull, para o serviço do perfil ativo e inicia o do outro. Só o perfil ativo funciona; um perfil em repouso não perde nada, porque a Workstation consulta ela própria o seu Origin.
- **Editar:** clique direito num cartão → **Editar**: nome e cor.
- **Eliminar:** clique direito num cartão → **Eliminar** e escreva o nome do perfil. As ligações, a lista de repositórios, as chaves, a base de dados e as suas linhas em `authorized_keys` são eliminadas, exceto as que outro perfil ainda precisa; as cópias de trabalho ficam. O perfil ativo e o único perfil não podem ser eliminados. O Origin e os Relay do perfil continuam a conhecer a sua chave: remova-o também lá.
- **Papel:** com dois ou mais perfis o papel não pode mudar.
- **Linha de comandos:** `rcynq` trabalha com o perfil ativo; `--profile <nome ou id>` escolhe outro, por exemplo `rcynq status --profile Trabalho`. `rcynq node reset --profile <nome>` elimina um perfil inativo com o seu nó. `--profile` não pode ser combinado com `--config` nem com `RCYNQ_CONFIG`.
- **Os convites** só chegam a um perfil enquanto ele está ativo.

## Atualizar a partir de uma versão anterior

As versões anteriores chamavam aos papéis Source, Mediator e Dest. Agora são Workstation, Relay e Origin.

1. Atualize **todos** os nós ao mesmo tempo: as versões antigas e novas não se entendem.
2. Inicie cada nó. A sua configuração é convertida sozinha; o ficheiro anterior fica guardado como `syncbridge.json.bak`. Passa para o perfil «Principal»; os seus dados ficam onde estão. Os caminhos relativos que contém são reescritos para indicarem os mesmos ficheiros; se `syncbridge.json.bak` já existir, a cópia chama-se `syncbridge.json.1.bak`.
3. Nos nós com servidor SSH prima uma vez **Papel e nós → Permitir ligações de nós**. Isso reescreve as linhas de chaves antigas, que permitiam mais do que agora é necessário.

## Se algo não funcionar

| Sintoma | Verificar |
|---|---|
| Uma ligação está offline | Execute o **Diagnóstico** nesse nó. A partir do vizinho: `Test-NetConnection <endereço> -Port 22` (Windows) ou `nc -vz <endereço> 22`. Para a variante B use a porta `18444`. |
| «O token de ligação está em falta ou é inválido» | O token de ligação partilhado difere entre a Workstation e o Origin. Copie-o novamente no separador **Papel e nós**. |
| Falta a chave de um nó | Exporte novamente o ficheiro dele com **Incluir a chave SSH pública do nó** assinalado e importe-o. |
| «trabalha com o repositório … e o patch é para …» | Os nós trabalham com repositórios diferentes. Mude um deles. |
| O Pull recusa por causa de alterações locais | Os ficheiros indicados foram editados e não enviados. Envie-os primeiro ou desfaça as edições. |
| O endereço de um nó mudou | Exporte o ficheiro dele com o novo endereço, importe-o nos vizinhos e prima **Permitir ligações de nós**. |

Os registos estão no separador **Registos** e em `data/logs`.
