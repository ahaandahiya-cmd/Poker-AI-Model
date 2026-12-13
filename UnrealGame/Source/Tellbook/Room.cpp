#include "Room.h"
#include "Components/VerticalBox.h"
#include "Camera/CameraActor.h"
#include "Camera/CameraComponent.h"
#include "Components/SceneComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/TextRenderComponent.h"
#include "Components/PointLightComponent.h"
#include "Engine/PointLight.h"
#include "Engine/StaticMesh.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialInterface.h"
#include "Serialization/JsonSerializer.h"
#include "Misc/Base64.h"
#include "Misc/Paths.h"
#include "Misc/CoreDelegates.h"
#include "HAL/PlatformProcess.h"
#include "Async/Async.h"
#include "TimerManager.h"
#include "GameFramework/GameUserSettings.h"
#include "Engine/Engine.h"

static const FVector SeatPositions[]={{-161,0,85},{161,0,85},{0,-246,85},{0,246,85}};
static const FLinearColor Felt(.022,.105,.085), Wood(.18,.067,.033), Brass(.55,.31,.10), Leather(.102,.026,.024);
ARoomMode::ARoomMode(){PrimaryActorTick.bCanEverTick=true;DefaultPawnClass=nullptr;}
void ARoomMode::BeginPlay(){
    Super::BeginPlay();BuildRoom();
    auto* PC=GetWorld()->GetFirstPlayerController();
    PC->SetViewTarget(Eye);PC->bShowMouseCursor=true;PC->SetInputMode(FInputModeGameAndUI());
    Panel=CreateWidget<URoomPanel>(PC,URoomPanel::StaticClass());Panel->AddToViewport();Panel->Build(this);
    FocusDelegate=FCoreDelegates::ApplicationWillDeactivateDelegate.AddUObject(this,&ARoomMode::LockFocus);
    Send("view");
}
void ARoomMode::EndPlay(const EEndPlayReason::Type Reason){
    ++Epoch;FCoreDelegates::ApplicationWillDeactivateDelegate.Remove(FocusDelegate);Super::EndPlay(Reason);
}
UStaticMeshComponent* ARoomMode::Mesh(FString Form,FVector Pos,FVector Scale,FLinearColor Color,bool Temporary){
    auto* C=NewObject<UStaticMeshComponent>(Stage);Stage->AddInstanceComponent(C);C->SetupAttachment(Stage->GetRootComponent());
    C->SetMobility(EComponentMobility::Movable);C->SetStaticMesh(Shapes.FindRef(Form));C->SetCollisionEnabled(ECollisionEnabled::NoCollision);
    C->SetRelativeLocation(Pos);C->SetRelativeScale3D(Scale);C->RegisterComponent();
    const FColor Key=Color.ToFColor(true);
    auto* Material=Palette.FindRef(Key);
    if(!Material && Surface){
        Material=UMaterialInstanceDynamic::Create(Surface,this);
        Material->SetVectorParameterValue("Color",Color);Palette.Add(Key,Material);
    }
    if(Material)C->SetMaterial(0,Material);
    if(Temporary)Pieces.Add(C);return C;
}
void ARoomMode::Caption(FString S,FVector Pos,float Size,FColor Color,bool Flat){
    auto* C=NewObject<UTextRenderComponent>(Stage);Stage->AddInstanceComponent(C);C->SetupAttachment(Stage->GetRootComponent());
    C->SetWorldSize(Size);C->SetText(FText::FromString(S));C->SetHorizontalAlignment(EHTA_Center);C->SetVerticalAlignment(EVRTA_TextCenter);
    C->SetTextRenderColor(Color);C->SetRelativeLocation(Pos);C->SetRelativeRotation(Flat?FRotator(90,180,0):(Eye->GetActorLocation()-Pos).Rotation());C->RegisterComponent();Pieces.Add(C);
}
void ARoomMode::BuildRoom(){
    Stage=GetWorld()->SpawnActor<AActor>();auto* Root=NewObject<USceneComponent>(Stage);Stage->SetRootComponent(Root);Root->RegisterComponent();
    for(FString S:{FString("Cube"),FString("Cylinder"),FString("Sphere")})
        Shapes.Add(S,LoadObject<UStaticMesh>(nullptr,*FString::Printf(TEXT("/Engine/BasicShapes/%s.%s"),*S,*S)));
    Surface=LoadObject<UMaterialInterface>(nullptr,TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
    Mesh("Cube",{0,0,-5},{18,20,.1},Wood);
    Mesh("Cube",{500,0,220},{.2,20,4.5},Wood);
    for(int i=-6;i<=6;i++){Mesh("Cube",{486,i*90.,215},{.09,.045,4.2},Brass);}
    Mesh("Cylinder",{0,0,34},{1.6,2.8,.68},Wood);
    Mesh("Cylinder",{0,0,74},{3.8,5.9,.15},Wood);
    Mesh("Cylinder",{0,0,79},{3.82,5.92,.035},Brass);
    Mesh("Cylinder",{0,0,82},{3.81,5.91,.065},Leather);
    Mesh("Cylinder",{0,0,85.2},{3.48,5.5,.025},Felt);
    for(auto P:SeatPositions){
        FVector Dir=P;Dir.Z=0;Dir.Normalize();FVector Chair=P+Dir*76;Chair.Z=49;
        Mesh("Cylinder",Chair,{.73,.76,.15},Leather);Mesh("Cylinder",Chair-FVector(0,0,24),{.20,.20,.47},Brass);
        auto* Back=Mesh("Cube",Chair+Dir*33+FVector(0,0,23),{.13,.65,.48},Leather);Back->SetWorldRotation(Dir.Rotation());
    }
    for(int i=-1;i<=1;i++){
        auto* L=GetWorld()->SpawnActor<APointLight>(FVector(i*180.,i*200.,330),FRotator::ZeroRotator);
        auto* Light=CastChecked<UPointLightComponent>(L->GetLightComponent());Light->SetMobility(EComponentMobility::Movable);
        Light->SetAttenuationRadius(1200);Light->SetIntensity(43000);Light->SetLightColor(i==1?FLinearColor(.76,.89,1):FLinearColor(1,.82,.62));Light->SetCastShadows(i==0);
    }
    Eye=GetWorld()->SpawnActor<ACameraActor>(FVector(-560,0,610),FRotator(-43,0,0));Eye->GetCameraComponent()->SetFieldOfView(54);Eye->GetCameraComponent()->bConstrainAspectRatio=false;Camera();
}
void ARoomMode::Camera(){Eye->SetActorRotation((LookAt-Eye->GetActorLocation()).Rotation());}
void ARoomMode::Tick(float dt){
    Super::Tick(dt);if(!Eye)return;
    FVector target=CloseView?FVector(-295,0,310):FVector(-560,0,610);
    if(!Eye->GetActorLocation().Equals(target,.1f)){Eye->SetActorLocation(FMath::VInterpTo(Eye->GetActorLocation(),target,dt,4));Camera();}
    if(TurnHalo){
        const float radius=.46f+.025f*FMath::Sin(GetWorld()->GetTimeSeconds()*3.4f);
        TurnHalo->SetRelativeScale3D(FVector(radius,radius,.014));
    }
    for(auto it=Destinations.CreateIterator();it;++it){
        auto* C=it.Key().Get();if(!C){it.RemoveCurrent();continue;}
        FVector P=FMath::VInterpTo(C->GetRelativeLocation(),it.Value(),dt,10);C->SetRelativeLocation(P);
        if(P.Equals(it.Value(),.1f)){C->SetRelativeLocation(it.Value());it.RemoveCurrent();}
    }
}
void ARoomMode::ClearPieces(){TurnHalo=nullptr;Destinations.Empty();for(auto* C:Pieces)if(C)C->DestroyComponent();Pieces.Empty();}
void ARoomMode::Cover(){ClearPieces();if(Panel && Panel->Box)Panel->Box->ClearChildren();}
void ARoomMode::LockFocus(){
    if(Page!="Table")return;
    ++Epoch;Busy=false;GetWorldTimerManager().ClearTimer(BotTimer);Page="Home";State.Reset();Cover();Panel->Build(this);Send("view");
}
void ARoomMode::PaintTable(){
    ClearPieces();if(Page!="Table" || !State.IsValid() || State->GetBoolField(TEXT("curtain")))return;
    int hand=State->GetNumberField(TEXT("Number"));bool deal=hand!=LastHand || LastSession!=State->GetStringField(TEXT("Id"));
    auto Card=[&](FVector pos,int id,bool animate){
        auto* card=Mesh("Cube",pos,{.38,.255,.007},id<0?Leather:FLinearColor(.96,.93,.83),true);
        if(id>=0){
            FString face=FString(TEXT("23456789TJQKA")).Mid(id%13,1)+FString(TEXT("CDHS")).Mid(id/13,1);
            Caption(face,pos+FVector(0,0,1),13,(id/13==1 || id/13==2)?FColor(155,42,48):FColor(24,28,33),true);
            Pieces.Last()->AttachToComponent(card,FAttachmentTransformRules::KeepWorldTransform);
        }
        if(animate){card->SetRelativeLocation(FVector(70,95,96));Destinations.Add(card,pos);}
    };
    auto& board=State->GetArrayField(TEXT("board"));
    for(int i=0;i<board.Num();i++)Card({0,(i-2)*30.,88},board[i]->AsNumber(),deal || i>=LastBoard);
    auto& seats=State->GetArrayField(TEXT("seats"));int actor=State->GetNumberField(TEXT("Actor"));
    if(deal || PreviousWagers.Num()!=seats.Num())PreviousWagers.Init(0,seats.Num());
    const int revision=State->GetNumberField(TEXT("Revision"));
    for(int i=0;i<seats.Num();i++){
        auto s=seats[i]->AsObject();auto P=SeatPositions[i];auto Pockets=s->GetArrayField(TEXT("pocket"));
        bool in=s->GetBoolField(TEXT("InHand")) && !s->GetBoolField(TEXT("Folded"));
        if(in)for(int c=0;c<2;c++){auto loc=P*.69+FVector(0,(c-.5)*27,0);loc.Z=88;Card(loc,Pockets.Num()==2?Pockets[c]->AsNumber():-1,deal);}
        const bool isHuman=s->GetBoolField(TEXT("human"));
        const FLinearColor accent=isHuman?FLinearColor(.18,.5,.48):FLinearColor(.52,.24,.15);
        FVector emblem(P.X*.94,P.Y*.94,88);
        if(i==actor)TurnHalo=Mesh("Cylinder",emblem,{.46,.46,.014},FLinearColor(.96,.46,.30),true);
        Mesh("Cylinder",emblem+FVector(0,0,1.2),{.39,.39,.018},Leather,true);
        // A broad shoulder and head share a plinth, so the silhouette reads from both cameras.
        Mesh("Sphere",emblem+FVector(0,0,6),{.13,.22,.10},accent,true);
        Mesh("Sphere",emblem+FVector(0,0,15),{.13,.13,.14},accent,true);
        if(i==(int)State->GetNumberField(TEXT("Dealer"))){
            const FVector button(P.X*.54,P.Y*.54-32,89);
            Mesh("Cylinder",button,{.17,.17,.024},FLinearColor(.94,.90,.77),true);
            Caption("D",button+FVector(0,0,1.4),10,FColor(32,28,27),true);
        }
        FString role=s->GetBoolField(TEXT("human"))?TEXT(""):TEXT("  [AI]");
        Caption(s->GetStringField(TEXT("Name"))+role,P+FVector(0,0,26),13,i==actor?FColor(255,188,109):FColor::White);
        Caption(FString::Printf(TEXT("%d pts  |  %d in"),(int)s->GetNumberField(TEXT("Stack")),(int)s->GetNumberField(TEXT("Round"))),P+FVector(0,0,10),9,FColor(221,221,210));
        int bet=s->GetNumberField(TEXT("Round"));int previous=PreviousWagers[i];PreviousWagers[i]=bet;
        if(!deal && revision!=LastRevision && s->GetNumberField(TEXT("Award"))>0){
            auto* payout=Mesh("Cylinder",{0,0,91},{.18,.18,.035},Brass,true);
            Destinations.Add(payout,FVector(P.X*.82,P.Y*.82,92));
        }
        int denominations[]={100,25,5,1};
        for(int j=0;j<4;j++){
            int count=bet/denominations[j];bet%=denominations[j];
            for(int k=0;k<FMath::Min(count,6);k++){
                FVector pos=P*.46+FVector(0,j*12-18,0);pos.Z=88+k*1.7;
                auto* chip=Mesh("Cylinder",pos,{.12,.12,.017},j%2?Brass:Leather,true);
                if(PreviousWagers[i]>previous && revision!=LastRevision){chip->SetRelativeLocation(FVector(P.X*.85,P.Y*.85,91));Destinations.Add(chip,pos);}
            }
        }
    }
    LastRevision=revision;LastHand=hand;LastBoard=board.Num();LastSession=State->GetStringField(TEXT("Id"));
    LookAt=FVector(0,0,85)+(actor>=0?FVector(SeatPositions[actor].X,SeatPositions[actor].Y,0)*.06:FVector::ZeroVector);Camera();
}
void ARoomMode::Send(const FString& cmd){
    if(Busy)return;Busy=true;auto Q=MakeShared<FJsonObject>();Q->SetNumberField(TEXT("protocol"),1);Q->SetStringField(TEXT("command"),cmd);
    if(State.IsValid() && State->HasField(TEXT("Id"))){Q->SetStringField(TEXT("id"),State->GetStringField(TEXT("Id")));Q->SetNumberField(TEXT("revision"),State->GetNumberField(TEXT("Revision")));Q->SetNumberField(TEXT("actor"),State->GetNumberField(TEXT("Actor")));}
    FString readyToken;
    if((cmd=="act" || cmd=="leave") && State.IsValid() && State->TryGetStringField(TEXT("readyToken"),readyToken))Q->SetStringField(TEXT("readyToken"),readyToken);
    Q->SetNumberField(TEXT("count"),Players);Q->SetNumberField(TEXT("humans"),Humans);Q->SetStringField(TEXT("difficulty"),Difficulty==0?"Quick":Difficulty==2?"Deep":"Standard");
    TArray<TSharedPtr<FJsonValue>> Names;for(const auto& N:PlayerNames)Names.Add(MakeShared<FJsonValueString>(N));Q->SetArrayField(TEXT("names"),Names);
    Q->SetStringField(TEXT("move"),Panel->Selected);Q->SetNumberField(TEXT("target"),Panel->Target);
    FString json;auto W=TJsonWriterFactory<>::Create(&json);FJsonSerializer::Serialize(Q,W);
    FTCHARToUTF8 utf(*json);FString args=FBase64::Encode(reinterpret_cast<const uint8*>(utf.Get()),utf.Length());
    FString exe=FPaths::Combine(FPlatformProcess::BaseDir(),TEXT("Tellbook.Intelligence.exe"));
    if(!FPaths::FileExists(exe))exe=FPaths::ConvertRelativePathToFull(FPaths::Combine(FPaths::ProjectDir(),TEXT("Binaries/Win64/Tellbook.Intelligence.exe")));
    int token=++Epoch;TWeakObjectPtr<ARoomMode> weak(this);
    Async(EAsyncExecution::ThreadPool,[weak,args,exe,token,cmd](){
        int32 code=-1;FString result,err;FPlatformProcess::ExecProcess(*exe,*args,&code,&result,&err);
        AsyncTask(ENamedThreads::GameThread,[weak,result,token,cmd](){
            auto* R=weak.Get();if(!R || R->Epoch!=token)return;R->Busy=false;
            TSharedPtr<FJsonObject> response;auto reader=TJsonReaderFactory<>::Create(result);
            if(!FJsonSerializer::Deserialize(reader,response) || !response.IsValid() || !response->GetBoolField(TEXT("ok"))){
                R->Cover();R->State.Reset();R->Page="Home";R->Panel->Selected.Empty();
                R->Message=response.IsValid()?response->GetStringField(TEXT("error")):TEXT("Local intelligence could not start.");
                R->Panel->Build(R);return;
            }
            R->Message.Empty();auto view=response->GetObjectField(TEXT("view"));
            if(cmd=="memory" || cmd=="remember" || cmd=="forget"){R->RememberOpponents=view->GetBoolField(TEXT("remember"));}
            else if(cmd=="stats" || cmd=="history"){
                R->Lines.Empty();for(auto& row:view->GetArrayField(TEXT("rows"))){TArray<FString> parts;for(auto& col:row->AsArray())parts.Add(col->AsString());R->Lines.Add(FString::Join(parts,TEXT("   |   ")));}
            }else{R->State=view;R->Panel->Selected.Empty();if(cmd=="start")R->Page="Table";}
            R->PaintTable();R->Panel->Build(R);
            if(R->Page=="Table" && R->State->GetNumberField(TEXT("Actor"))>=0 && !R->State->GetBoolField(TEXT("human")))
                R->GetWorldTimerManager().SetTimer(R->BotTimer,[weak](){if(auto* mode=weak.Get())mode->Send("ai");},.65f,false);
        });
    });
}